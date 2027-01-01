import tempfile
import unittest
from pathlib import Path
from uuid import uuid4
from concurrent.futures import ThreadPoolExecutor

from fastapi.testclient import TestClient
from server import backup, create_app, manage

def auth(key):
    return {"Authorization": "Bearer " + key}

def result(points, **kwargs):
    score = dict(id=uuid4().hex + "-end", slot=1, mode="PRACTICE", stage="", points=points,
                 continues=0, players=1, cleared=True)
    score.update(kwargs)
    return score

class Competition(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.file = Path(self.temp.name) / "data.sqlite3"
        self.client = TestClient(create_app(self.file))
        self.anna = auth(manage(self.file, "new", "Friends", "Anna"))
        self.erik = auth(manage(self.file, "invite", "Friends", "Erik"))
        self.other = auth(manage(self.file, "new", "Neighbours", "Anna"))

    def post(self, headers, event):
        return self.client.post("/api/scores", json=event, headers=headers)

    def board(self, headers):
        return self.client.get("/api/board", headers=headers).json()["records"]

    def test_isolation_and_restart(self):
        self.assertEqual(self.client.get("/api/board").status_code, 401)
        self.assertEqual(self.post(auth("incorrect"), result(99)).status_code, 401)
        self.assertEqual(self.post(self.anna, result(2010)).status_code, 200)
        self.assertEqual(self.post(self.erik, result(4000)).status_code, 200)
        self.post(self.erik, result(10))
        self.post(self.other, result(8900))
        self.client = TestClient(create_app(self.file))
        self.assertEqual([r["points"] for r in self.board(self.anna)], [4000, 2010])
        self.assertEqual([r["name"] for r in self.board(self.erik)], ["Erik", "Anna"])
        self.assertEqual([r["points"] for r in self.board(self.other)], [8900])

    def test_deduplication(self):
        e = result(300)
        with ThreadPoolExecutor(max_workers=5) as pool:
            responses = list(pool.map(lambda _: self.post(self.anna, e).json(), range(10)))
        self.assertEqual(sum(r["stored"] for r in responses), 1)
        self.assertEqual(self.post(self.anna, {**e, "points": 400}).status_code, 409)

    def test_one_time_code(self):
        invitation=manage(self.file,"code","Friends","Pat")
        self.assertRegex(invitation,r"^[A-HJ-NP-Z2-9]{5}-[A-HJ-NP-Z2-9]{5}$")
        def redeem(_):
            return self.client.post("/api/join",json={"code":invitation.replace("-","")})
        with ThreadPoolExecutor(max_workers=2) as pool:
            results=list(pool.map(redeem,range(2)))
        self.assertEqual(sorted(r.status_code for r in results),[200,401])
        token=next(r.json()["key"] for r in results if r.status_code==200)
        self.assertEqual(self.client.get("/api/me",headers=auth(token)).json()["name"],"Pat")
        with self.assertRaises(ValueError):
            manage(self.file,"code","Friends","Pat")
        self.assertTrue(self.post(auth(token),result(6000)).json()["stored"])
        invitation=manage(self.file,"recover","Friends","Pat")
        self.assertEqual(self.client.get("/api/me",headers=auth(token)).status_code,401)
        replacement=manage(self.file,"code","Friends","Pat")
        self.assertEqual(redeem(None).status_code,401)
        invitation=replacement
        fresh=redeem(None).json()["key"]
        self.assertEqual(self.board(auth(fresh))[0]["points"],6000)
        self.assertEqual(redeem(None).status_code,401)
        invitation=manage(self.file,"code","Friends","Chris")
        manage(self.file,"revoke","Friends","Chris")
        self.assertEqual(redeem(None).status_code,401)

    def test_device_bests(self):
        old=result(5000)
        self.assertTrue(self.post(self.anna,old).json()["stored"])
        self.assertEqual(self.post(self.anna,{**old,"device":"mouse"}).status_code,409)
        self.assertEqual(self.post(self.anna,result(99,device="touch")).status_code,422)
        expected={"mouse":3200,"lightgun":1100,"gamepad":200,"keyboard":70}
        for name,points in expected.items():
            for value in [points,points-1]:
                self.assertEqual(self.post(self.anna,result(value,device=name)).status_code,200)
        rows=self.board(self.anna)
        self.assertEqual(len(rows),5)
        self.assertEqual({r["device"]:r["points"] for r in rows},{**expected,"legacy":5000})

    def test_backup(self):
        self.post(self.erik, result(777))
        snapshot = backup(self.file)
        self.post(self.erik, result(1234))
        self.assertEqual(self.board(self.anna)[0]["points"], 1234)
        self.client = TestClient(create_app(snapshot))
        self.assertEqual(self.board(self.anna)[0]["points"], 777)
        self.assertEqual(self.board(self.other), [])

    def test_activity(self):
        self.post(self.erik, result(777))
        self.post(self.other, result(999))
        self.post(self.anna, result(500, stage="C01.P", id=uuid4().hex+"-1"))
        self.post(self.erik, result(101))
        data = self.client.get("/api/board?activity=1", headers=self.anna).json()
        self.assertEqual([x["points"] for x in data["recent"]], [101, 777])
        self.assertEqual([x["points"] for x in data["records"]], [777, 500])
        self.assertGreater(data["recent"][0]["seq"],data["recent"][1]["seq"])
        self.assertNotIn("recent",self.client.get("/api/board",headers=self.anna).json())

    def test_categories(self):
        events = [result(30), result(31, players=2), result(32, continues=1),
                  result(33, mode="INSANE"), result(34, mode="KIDS"),
                  result(35, stage="B09.P", id=uuid4().hex+"-1")]
        for e in events:
            self.assertEqual(self.post(self.anna, e).status_code, 200)
        self.assertEqual(len(self.board(self.anna)), 6)

    def test_validation(self):
        for event in (result(-1), result(True), result(500, name="Erik"),
                      result(100, stage="A01.P"), result(900, mode="???")):
            self.assertEqual(self.post(self.anna, event).status_code, 422)
        self.assertEqual(self.board(self.anna), [])

    def test_revoke_rotate(self):
        self.post(self.anna, result(55))
        manage(self.file, "revoke", "Friends", "Anna")
        self.assertEqual(self.post(self.anna, result(88)).status_code, 401)
        self.assertEqual(self.client.get("/api/board", headers=self.anna).status_code, 401)
        new = auth(manage(self.file, "rotate", "Friends", "Anna"))
        self.assertEqual(self.board(new)[0]["points"], 55)

if __name__ == "__main__":
    unittest.main()
