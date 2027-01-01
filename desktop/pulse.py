"""Local desktop reporting process. JSON in and out, tokens stay in the OS vault."""
import datetime as dt
import json
import sqlite3
import sys
import uuid
from pathlib import Path
from zoneinfo import ZoneInfo

ROOT = Path.home()/".pulse"
ASSETS = Path(__file__).parent
if not getattr(sys, "frozen", False):
    ASSETS = ASSETS.parent/"shared"/"assets"
SCOPES = ["https://www.googleapis.com/auth/admob."+s for s in ("readonly","report")]
SERVICE = "studio.pulse.admob"
DAY = dt.timedelta(days=1)
TODAY = dt.datetime.now(ZoneInfo("America/Los_Angeles")).date()
SPEC = json.loads((ASSETS/"studio.json").read_text(encoding="utf8"))
METRICS = ["ESTIMATED_EARNINGS","CLICKS","IMPRESSIONS","AD_REQUESTS","MATCHED_REQUESTS"]


def vault():
    if sys.platform == "darwin":
        from keyring.backends.macOS import Keyring
    elif sys.platform == "win32":
        from keyring.backends.Windows import WinVaultKeyring as Keyring
    else:
        raise RuntimeError("Unsupported vault")
    return Keyring()


class ClientSetupError(Exception):
    pass


def save_account(db, credentials, profile, previous=""):
    email = profile.get("email")
    if profile.get("email_verified") is not True or not email:
        raise ValueError("Google email unavailable")
    existing = db.execute("select id from identities where email=?", (email,)).fetchone()
    key = existing[0] if existing else str(uuid.uuid4())
    if previous:
        if existing or not db.execute("select id from accounts where id=? and id not in (select id from identities)", (previous,)).fetchone():
            raise ValueError("Account already connected")
        key = previous
    vault().set_password(SERVICE,key,credentials.to_json())
    with db:
        db.execute("insert or ignore into accounts values (?)",(key,))
        db.execute("insert or replace into identities values (?,?)",(key,email))
        if previous:
            db.execute("delete from cache")


def connect(db, previous=""):
    try:
        config = json.loads((ROOT/"client.json").read_text(encoding="utf8"))
        client = config["installed"]
        if not all(client.get(k) for k in ("client_id","client_secret","auth_uri","token_uri")):
            raise ValueError()
    except (OSError, ValueError, KeyError, TypeError, AttributeError):
        raise ClientSetupError() from None
    from google_auth_oauthlib.flow import InstalledAppFlow
    flow = InstalledAppFlow.from_client_config(config, SCOPES + ["openid", "https://www.googleapis.com/auth/userinfo.email"], autogenerate_code_verifier=True)
    credentials = flow.run_local_server(host="127.0.0.1", port=0, authorization_prompt_message=None,
                                        prompt="select_account consent", timeout_seconds=180)
    if not credentials or not credentials.refresh_token:
        raise RuntimeError("Missing consent")
    from google.auth.transport.requests import AuthorizedSession
    with AuthorizedSession(credentials) as session:
        response = session.get("https://openidconnect.googleapis.com/v1/userinfo", timeout=15)
        response.raise_for_status()
        save_account(db, credentials, response.json(), previous)


def pages(session,path,field):
    token = None
    while True:
        response = session.get("https://admob.googleapis.com/v1/"+path, params={"pageToken":token},timeout=30)
        response.raise_for_status()
        result = response.json()
        yield from result.get(field,[])
        token = result.get("nextPageToken")
        if not token:
            break


def discover(keys):
    from google.oauth2.credentials import Credentials
    from google.auth.transport.requests import AuthorizedSession
    def sessions():
        for key in keys:
            info = json.loads(vault().get_password(SERVICE,key))
            session = AuthorizedSession(Credentials.from_authorized_user_info(info,info.get("scopes") or SCOPES))
            session.account_key = key
            yield session
    return unique_publishers(sessions())


def unique_publishers(sessions):
    publishers = {}
    # Preserve the reporting zone and connection for each unique publisher.
    for session in sessions:
        session.zones = {}
        for account in pages(session,"accounts","account"):
            session.zones[account["name"]] = account.get("reportingTimeZone")
            publishers.setdefault(account["name"],session)
    return publishers


def local_today(zone):
    return dt.datetime.now(ZoneInfo(zone)).date() if zone else TODAY


def fetch(publishers,currency,kind,dim):
    def date(d):
        return dict(year=d.year,month=d.month,day=d.day)
    rows = []
    # Omitting timeZone uses the same day boundary as the publisher console.
    for publisher,session in publishers.items():
        zone = getattr(session,"zones",{})
        today = local_today(zone.get(publisher) if isinstance(zone,dict) else None)
        spec = dict(dateRange=dict(startDate=date(today-61*DAY),endDate=date(today)),
                    dimensions=["DATE","APP"]+([dim] if dim else []),metrics=METRICS,
                    localizationSettings=dict(currencyCode=currency))
        apps = {a["appId"]:a.get("linkedAppInfo",{}).get("displayName") or a["manualAppInfo"]["displayName"]
                for a in pages(session,publisher+"/apps","apps")}
        url = f"https://admob.googleapis.com/v1/{publisher}/{kind}Report:generate"
        response = session.post(url,json={"reportSpec":spec},timeout=60)
        response.raise_for_status()
        stream = response.json()
        footer = stream[-1]["footer"]
        if footer.get("warnings") or int(footer.get("matchingRowCount",0))>sum("row" in x for x in stream):
            raise ValueError("Incomplete report")
        for item in stream:
            if "row" not in item:
                continue
            dimensions = item["row"]["dimensionValues"]
            values = item["row"]["metricValues"]
            app = dimensions["APP"]["value"]
            metrics = [int(values.get(m,{}).get("integerValue" if i else "microsValue",0))
                       for i,m in enumerate(METRICS)]
            rows.append([dimensions["DATE"]["value"],publisher,app,apps.get(app,app),
                         dimensions.get(dim,{}).get("displayLabel") or dimensions.get(dim,{}).get("value",""),*metrics])
    return rows


def sample(currency):
    factor = dict(USD=1,GBP=.79,EUR=.92,JPY=150,CAD=1.36,INR=83)[currency]
    apps = json.loads((ASSETS/"sample.json").read_text(encoding="utf8"))
    for d in range(62):
        for i,(pub,name,value) in enumerate(apps):
            n = 1 if not d else .845 if d==1 else .35+(d*79+i*7)%59*.01
            yield [(TODAY-d*DAY).strftime("%Y%m%d"),pub,name,name,["US","GB","JP"][i],
                   int(value*factor*n),int(420*n),int(20400*n),int(32000*n),int(28000*n)]


def summarize(rows,c,zones=None):
    currency = c.get("Currency","USD")
    def money(v):
        scale,suffix = 1,""
        if c.get("Compact")=="On":
            for k,s in [(1e9,"B"),(1e6,"M"),(1e3,"K")]:
                if abs(v)>=k:
                    scale,suffix=k,s
                    break
        return f"{currency} {v/scale:,.{int(c.get('Decimals',2))}f}{suffix}"
    def ratio(a,b):
        return f"{a/b:.1%}" if b else "—"
    period = c.get("Period","Today")
    zones = zones or {}
    selected = c.get("Account","All")
    pubs = sorted(set(zones) | {r[1] for r in rows})
    result = dict(publishers=pubs,apps={r[2]:r[3] for r in rows if selected in ("All",r[1])})
    active = {pub for _,pub,app,*_ in rows if selected in ("All",pub) and c.get("App","All") in ("All",app)}
    if not active:
        active = {pub for pub in pubs if selected in ("All",pub)}
    dates = {pub:local_today(zones.get(pub)) for pub in active}
    zone_names = sorted({zones.get(pub) or "America/Los_Angeles" for pub in active})
    result["reportZone"] = zone_names[0] if len(zone_names)==1 else "Publisher local time"
    result["reportDay"] = max(dates.values(),default=TODAY).isoformat()
    offset = int(period in ("Yesterday","7 days","30 days"))
    lengths = {"7 days":7,"30 days":30}
    days = lengths.get(period,max((d.day for d in dates.values()),default=1) if period=="Month" else 1)
    if c.get("Privacy")=="On":
        return dict(earnings="••••",growth="",trend=[],ranking=[],metrics={},goal=0,detail={},publishers=[],apps={})
    daily,ranking,detail,scores = {},{},{},{}
    totals = [0]*5
    previous = goal = 0
    overview = [0]*4
    history = [[0]*5 for _ in range(14)]
    units = {}
    for date,pub,app,name,label,*metrics in rows:
        if c.get("Account","All") not in ("All",pub) or c.get("App","All") not in ("All",app):
            continue
        today = dates[pub]
        day = dt.date.fromisoformat(date)
        delta = (today-day).days
        age = delta-offset
        span = today.day if period=="Month" else days
        start = today.replace(day=1)
        if delta in (0,1):
            overview[delta] += metrics[0]
        if start <= day <= today:
            overview[2] += metrics[0]
        if (start-DAY).replace(day=1) <= day < start:
            overview[3] += metrics[0]
        if 1 <= delta <= 14:
            index = delta-1
            history[index] = [a+b for a,b in zip(history[index],metrics)]
            if label:
                pair = units.setdefault(label,[0,0])
                pair[index//7] += metrics[0]
        if span <= age < 2*span:
            previous += metrics[0]
        if 0 <= age < ((today-offset*DAY).day if c.get("Cycle")=="Monthly" else 1):
            goal += metrics[0]
        daily[age] = daily.get(age,0)+metrics[0]
        if 0<=age<span:
            totals = [a+b for a,b in zip(totals,metrics)]
            scores[app] = scores.get(app,0)+metrics[{"Clicks":1,"Impressions":2}.get(c.get("Rank by"),0)]
            ranking[app] = ranking.get(app,0)+metrics[0]
            detail[label] = detail.get(label,0)+metrics[0]
    micros,clicks,imps,requests,matched = totals

    change = {"Off":"","Absolute":money((micros-previous)/1e6)}.get(c.get("Comparison"),ratio(micros-previous,previous))
    def activity(values):
        e,click,imp,req,match = values
        return [e/1e6,req,imp,100*match/req if req else None,e/1000/imp if imp else None,click]
    weeks = [activity([sum(col) for col in zip(*week)]) for week in (history[:7],history[7:])]
    result["weekly"] = weeks
    result["series"] = list(reversed([activity(row) for row in history]))
    result["summary"] = [money(v/1e6) for v in overview]
    result["unitRows"] = [[key,money(v/1e6),ratio(v-old,old)] for key,(v,old) in sorted(units.items(),key=lambda x:-x[1][0])]
    window = {"7 days":7,"30 days":30}.get(c.get("Trend window"),max(days,7))
    return dict(result,earnings=money(micros/1e6),growth=change,
                goal=goal/1e6/max(1,float(c.get("Target",500))),
                trend=[daily.get(i,0)/1e6 for i in reversed(range(window))],
                ranking=[[result["apps"][a],money(v/1e6)] for a,v in sorted(ranking.items(),key=lambda x:-scores[x[0]])],
                detail={k:money(v/1e6) for k,v in detail.items() if k},
                metrics={"CTR":ratio(clicks,imps),"eCPM":money(micros/1000/imps) if imps else "—",
                         "Clicks":str(clicks),"Impressions":str(imps),"Requests":str(requests),
                         "Match rate":ratio(matched,requests),"Show rate":ratio(imps,matched)})


def run(db,request):
    db.executescript("create table if not exists accounts(id text primary key);"
                     "create table if not exists cache(k text primary key,stamp text,data text);")
    db.execute("create table if not exists identities(id text primary key,email text unique)")
    op = request.get("op","read")
    status = ""
    try:
        if op=="connect":
            connect(db,request.get("id",""))
        if op=="remove":
            key = request["id"]
            if db.execute("select id from accounts where id=?",(key,)).fetchone():
                vault().delete_password(SERVICE,key)
                db.execute("delete from identities where id=?",(key,))
                db.execute("delete from accounts where id=?",(key,))
                db.execute("delete from cache")
                db.commit()
    except ClientSetupError:
        status = "Google setup required. Save a Desktop app OAuth JSON file as ~/.pulse/client.json."
    except Exception as exc:
        status = "Account error · "+type(exc).__name__
    keys = sorted(x[0] for x in db.execute("select id from accounts"))
    c = request.get("config",{})
    currency = c.get("Currency","USD")
    kind,dim = request.get("kind","network"),request.get("dim","")
    assert kind in ("network","mediation")
    k = json.dumps(["publisher-local-v1",keys,currency,kind,dim])
    zones, owners = {}, {}
    stamp = ""
    if not keys:
        rows = list(sample(currency))
        status = status or "Sample data"
    else:
        if op in ("sync","connect","remove") and not status:
            try:
                sessions = discover(keys)
                zones = {pub:s.zones[pub] for pub,s in sessions.items()}
                owners = {pub:s.account_key for pub,s in sessions.items()}
                data = dict(rows=fetch(sessions,currency,kind,dim),zones=zones,owners=owners)
                stamp = dt.datetime.now().isoformat(timespec="minutes")
                with db:
                    db.execute("insert or replace into cache values(?,?,?)",(k,stamp,json.dumps(data)))
            except Exception as exc:
                status = "Refresh failed · "+type(exc).__name__
        cached = db.execute("select stamp,data from cache where k=?",(k,)).fetchone()
        if cached:
            stamp, payload = cached[0], json.loads(cached[1])
            rows,zones,owners = payload["rows"],payload["zones"],payload["owners"]
        else:
            stamp,rows = "No cached report",[]
    result = summarize(rows,c,zones)
    if not request.get("dashboard"):
        for field in ("summary","weekly","series","unitRows"):
            result.pop(field,None)
    if dim != "AD_UNIT" or not keys:
        result.pop("unitRows",None)
    if request.get("dashboard") and c.get("Privacy") != "On":
        emails = dict(db.execute("select id,email from identities"))
        result["publisherLabels"] = {pub:emails[key] for pub,key in owners.items() if key in emails}
    if keys and not cached:
        result.pop("summary",None)
        result.pop("weekly",None)
        result.update(earnings="—",growth="",trend=[],metrics={})
    if request.get("settings") and c.get("Privacy") != "On":
        result["emails"] = dict(db.execute("select id,email from identities"))
    return dict(result,status=(status+" "+stamp).strip(),accounts=keys)


if __name__=="__main__":
    sys.stdin.reconfigure(encoding="utf-8")
    ROOT.mkdir(mode=0o700,exist_ok=True)
    with sqlite3.connect(ROOT/"reports.sqlite") as db:
        print(json.dumps(run(db,json.load(sys.stdin))))
