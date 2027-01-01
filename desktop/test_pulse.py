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
        stream[-1]["footer"]["matchingRowCount"]="42"
        with self.assertRaises(ValueError):
            p.fetch({"accounts/pub-x":session},"USD","network","")

if __name__=="__main__":
    unittest.main()
