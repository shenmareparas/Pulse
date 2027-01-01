import unittest
from unittest.mock import Mock,patch
import sqlite3
import pulse as p

class Tests(unittest.TestCase):
    def setUp(self):
        self.db=sqlite3.connect(":memory:")
        self.addCleanup(self.db.close)
        self.sample=p.run(self.db,{})
        self.db.execute("insert into accounts values ('a')")
        self.db.commit()

    def test_missing_or_invalid_client(self):
        from tempfile import TemporaryDirectory
        from pathlib import Path
        with TemporaryDirectory() as folder, patch("pulse.ROOT", Path(folder)):
            for data in (None, "{", '{"installed":{"client_id":"example"}}'):
                if data:
                    (Path(folder)/"client.json").write_text(data)
                result = p.run(self.db, {"op":"connect"})
                self.assertIn("Google setup required", result["status"])

    @patch("pulse.vault")
    def test_account_labels(self, vault):
        profile = {"email":"one@example.org","email_verified":True}
        p.save_account(self.db, Mock(), profile, "a")
        p.save_account(self.db, Mock(), profile)
        p.save_account(self.db, Mock(), dict(profile,email="two@example.org"))
        result = p.run(self.db, {"settings":True})
        self.assertEqual(result["emails"]["a"],profile["email"])
        self.assertEqual(set(result["emails"].values()),{"one@example.org","two@example.org"})
        self.assertEqual(len(result["accounts"]),2)
        self.assertNotIn("emails",p.run(self.db,{}))
        self.assertNotIn("emails",p.run(self.db,{"settings":True,"config":{"Privacy":"On"}}))
        with patch("pulse.discover",side_effect=ConnectionError()):
            removed = p.run(self.db,{"settings":True,"op":"remove","id":"a"})
        self.assertNotIn("a", removed["emails"])
        self.assertEqual(len(removed["emails"]),1)

    def test_samples(self):
        self.assertEqual(self.sample["earnings"],"USD 248.63")
        self.assertEqual(self.sample["growth"],"18.3%")
        self.assertEqual(self.sample["metrics"]["CTR"],"2.1%")
        self.assertIn("Reminders",self.sample["ranking"][-1][0])

    def test_pagination_and_dedup(self):
        first,second=Mock(),Mock()
        first.get.side_effect=[Mock(json=lambda:{"account":[{"name":"pub1"}],"nextPageToken":"next"}),
                               Mock(json=lambda:{"account":[{"name":"pub2"}]})]
        second.get.return_value.json.return_value={"account":[{"name":"pub2"}]}
        self.assertEqual(p.unique_publishers([first,second]),{"pub1":first,"pub2":first})
        self.assertEqual(first.get.call_args.kwargs["params"]["pageToken"],"next")

    def test_cache(self):
        with patch("pulse.discover",return_value={}),patch("pulse.fetch",return_value=list(p.sample("USD"))):
            self.assertEqual(p.run(self.db,{"op":"sync"})["earnings"],"USD 248.63")
        for error in [PermissionError("expired"),ConnectionError("offline")]:
            with patch("pulse.discover",side_effect=error):
                cached=p.run(self.db,{"op":"sync"})
                self.assertIn("failed",cached["status"])
                self.assertEqual(cached["earnings"],"USD 248.63")
                for query in [{"kind":"mediation"},{"config":{"Currency":"GBP"}},{"dim":"COUNTRY"}]:
                    self.assertEqual(p.run(self.db,query)["earnings"],"—")

    def test_publisher_midnight_and_completed_week(self):
        def row(date,pub,n):
            return [date,pub,pub,pub,"Banner",n*1000000,2,20,100,50]
        rows=[row("20270101","a",12),row("20261231","a",11),row("20261225","a",1),
              row("20261224","a",6),row("20261231","b",3)]
        dates={"east":p.dt.date(2027,1,1),"west":p.dt.date(2026,12,31)}
        with patch("pulse.local_today",side_effect=dates.get):
            zones={"a":"east","b":"west"}
            both=p.summarize(rows,{},zones)
            self.assertEqual(both["earnings"],"USD 15.00")
            single=p.summarize(rows,{"App":"a"},zones)
            self.assertEqual(single["summary"],["USD 12.00","USD 11.00","USD 12.00","USD 18.00"])
            self.assertEqual(single["weekly"][0],[12,200,40,50,300,4])
            self.assertEqual(single["unitRows"],[["Banner","USD 12.00","100.0%"]])
            self.assertEqual(p.summarize(rows,{"Account":"a","Period":"7 days"},zones)["earnings"],"USD 12.00")
            self.assertNotIn("summary",p.summarize(rows,{"Privacy":"On"},zones))

    def test_money(self):
        rows=list(p.sample("JPY"))
        rows[0][5]=98765432100000000
        self.assertEqual(p.summarize(rows,{"Compact":"On","Currency":"JPY"})["earnings"],"JPY 98.77B")
        self.assertFalse(p.summarize(rows,{"Privacy":"On"})["ranking"])

    def test_api(self):
        session=Mock()
        session.get.return_value.json.return_value={"apps":[{"appId":"a","manualAppInfo":{"displayName":"App"}}]}
        row={"dimensionValues":{"DATE":{"value":p.TODAY.strftime("%Y%m%d")},"APP":{"value":"a"}},
             "metricValues":{"ESTIMATED_EARNINGS":{"microsValue":"2340000"}}}
        stream=[{"header":{}},{"row":row},{"footer":{"matchingRowCount":"1"}}]
        session.post.return_value.json.return_value=stream
        rows=p.fetch({"accounts/pub-x":session},"USD","network","")
        self.assertEqual(p.summarize(rows,{})["earnings"],"USD 2.34")
        self.assertNotIn("timeZone",session.post.call_args.kwargs["json"]["reportSpec"])
        stream[-1]["footer"]["matchingRowCount"]="42"
        with self.assertRaises(ValueError):
            p.fetch({"accounts/pub-x":session},"USD","network","")

if __name__=="__main__":
    unittest.main()
