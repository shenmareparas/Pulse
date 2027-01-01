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


def connect(db):
    from google_auth_oauthlib.flow import InstalledAppFlow
    flow = InstalledAppFlow.from_client_secrets_file(str(ROOT/"client.json"), SCOPES,
                                                     autogenerate_code_verifier=True)
    credentials = flow.run_local_server(host="127.0.0.1", port=0, authorization_prompt_message=None,
                                        prompt="select_account consent", timeout_seconds=180)
    if not credentials or not credentials.refresh_token:
        raise RuntimeError("Missing consent")
    key = str(uuid.uuid4())
    vault().set_password(SERVICE,key,credentials.to_json())
    db.execute("insert into accounts values (?)",(key,))
    db.commit()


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
            yield AuthorizedSession(Credentials.from_authorized_user_info(info,SCOPES))
    return unique_publishers(sessions())


def unique_publishers(sessions):
    publishers = {}
    for session in sessions:
        for account in pages(session,"accounts","account"):
            publishers.setdefault(account["name"],session)
    return publishers


def fetch(publishers,currency,kind,dim):
    def date(d):
        return dict(year=d.year,month=d.month,day=d.day)
    spec = dict(dateRange=dict(startDate=date(TODAY-59*DAY),endDate=date(TODAY)),
                dimensions=["DATE","APP"]+([dim] if dim else []),metrics=METRICS,
                timeZone="America/Los_Angeles",localizationSettings=dict(currencyCode=currency))
    rows = []
    for publisher,session in publishers.items():
        apps = {a["appId"]:a["manualAppInfo"]["displayName"] for a in pages(session,publisher+"/apps","apps")}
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
                         dimensions.get(dim,{}).get("value",""),*metrics])
    return rows


def sample(currency):
    factor = dict(USD=1,GBP=.79,EUR=.92,JPY=150,CAD=1.36,INR=83)[currency]
    apps = json.loads((ASSETS/"sample.json").read_text(encoding="utf8"))
    for d in range(60):
        for i,(pub,name,value) in enumerate(apps):
            n = 1 if not d else .845 if d==1 else .35+(d*79+i*7)%59*.01
            yield [(TODAY-d*DAY).strftime("%Y%m%d"),pub,name,name,["US","GB","JP"][i],
                   int(value*factor*n),int(420*n),int(20400*n),int(32000*n),int(28000*n)]


def summarize(rows,c):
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
    end = TODAY-DAY if period=="Yesterday" else TODAY
    days = {"7 days":7,"30 days":30,"Month":end.day}.get(period,1)
    result = dict(publishers=sorted({r[1] for r in rows}),apps={r[2]:r[3] for r in rows})
    if c.get("Privacy")=="On":
        return dict(earnings="••••",growth="",trend=[],ranking=[],metrics={},goal=0,detail={},publishers=[],apps={})
    daily,ranking,detail,scores = {},{},{},{}
    totals = [0]*5
    for date,pub,app,name,label,*metrics in rows:
        if c.get("Account","All") not in ("All",pub) or c.get("App","All") not in ("All",app):
            continue
        age = (end-dt.date.fromisoformat(date)).days
        daily[age] = daily.get(age,0)+metrics[0]
        if 0<=age<days:
            totals = [a+b for a,b in zip(totals,metrics)]
            scores[app] = scores.get(app,0)+metrics[{"Clicks":1,"Impressions":2}.get(c.get("Rank by"),0)]
            ranking[app] = ranking.get(app,0)+metrics[0]
            detail[label] = detail.get(label,0)+metrics[0]
    micros,clicks,imps,requests,matched = totals
    previous = sum(daily.get(i,0) for i in range(days,2*days))
    change = {"Off":"","Absolute":money((micros-previous)/1e6)}.get(c.get("Comparison"),ratio(micros-previous,previous))
    goal = sum(daily.get(i,0) for i in range(end.day if c.get("Cycle")=="Monthly" else 1))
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
    op = request.get("op","read")
    status = ""
    try:
        if op=="connect":
            connect(db)
        if op=="remove":
            key = request["id"]
            if db.execute("select id from accounts where id=?",(key,)).fetchone():
                vault().delete_password(SERVICE,key)
                db.execute("delete from accounts where id=?",(key,))
                db.execute("delete from cache")
                db.commit()
    except Exception as exc:
        status = "Account error · "+type(exc).__name__
    keys = sorted(x[0] for x in db.execute("select id from accounts"))
    c = request.get("config",{})
    currency = c.get("Currency","USD")
    kind,dim = request.get("kind","network"),request.get("dim","")
    assert kind in ("network","mediation")
    k = json.dumps([keys,currency,kind,dim])
    stamp = ""
    if not keys:
        rows = list(sample(currency))
        status = status or "Sample data"
    else:
        if op in ("sync","connect","remove") and not status:
            try:
                data = fetch(discover(keys),currency,kind,dim)
                stamp = dt.datetime.now().isoformat(timespec="minutes")
                with db:
                    db.execute("insert or replace into cache values(?,?,?)",(k,stamp,json.dumps(data)))
            except Exception as exc:
                status = "Refresh failed · "+type(exc).__name__
        cached = db.execute("select stamp,data from cache where k=?",(k,)).fetchone()
        stamp,rows = (cached[0],json.loads(cached[1])) if cached else ("No cached report",[])
    result = summarize(rows,c)
    if keys and not cached:
        result.update(earnings="—",growth="",trend=[],metrics={})
    return dict(result,status=(status+" "+stamp).strip(),accounts=keys)


if __name__=="__main__":
    sys.stdin.reconfigure(encoding="utf-8")
    ROOT.mkdir(mode=0o700,exist_ok=True)
    with sqlite3.connect(ROOT/"reports.sqlite") as db:
        print(json.dumps(run(db,json.load(sys.stdin))))
