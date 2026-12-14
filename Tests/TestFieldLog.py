import unittest
from FieldLog import inspect, aggregate


class Checks(unittest.TestCase):
    def setUp(self):
        self.report = dict(schema="wrenchkin-qa-v2", legs=[dict(
            attempt=1, mission=2, result="Delivered", creditsBefore=120, creditsAfter=320, reward=200,
            seconds=45, nearRollSeconds=0, frames=900, hitches=0, p95Ms=19, stalls=0, tows=0)])

    def test_delivery(self):
        result = inspect(self.report)
        self.assertEqual(result["completed"], [2])
        self.assertEqual(result["runs"][0]["issues"], [])

    def test_flags(self):
        self.report["legs"][0].update(stalls=2, tows=1, creditsAfter=520, hitches=90, nearRollSeconds=1)
        self.report.update(errors=1, droppedEvents=2)
        result = inspect(self.report)
        self.assertEqual(len(result["flags"]), 2)
        self.assertEqual(len(result["runs"][0]["issues"]), 5)

    def test_marker_context(self):
        self.report.update(events=[dict(attempt=1, t=7, type="tow", detail="z=12")],
            samples=[dict(attempt=a, t=t, phase="Loaded", stallSeconds=1, z=12.4)
                     for a,t in [(1,4),(1,6),(2,6),(1,8)]])
        row = inspect(self.report)["runs"][0]
        self.assertEqual([r["t"] for r in row["markers"][0]["previous"]], [6])
        self.assertEqual(row["pair_metre_stall_bins"][0]["samples"], 3)

    def test_duplicate_and_build_separation(self):
        self.report["samples"] = [dict(attempt=1, phase="Loaded", z=27, stallSeconds=2, wheels=1)]*4
        second = dict(self.report, samples=[dict(attempt=1, phase="Loaded", z=27, stallSeconds=2, wheels=2)])
        rows = aggregate([self.report, self.report, second])
        self.assertEqual(len(rows), 2)
        self.assertEqual(rows[0]["attempts"], 1)
        self.assertEqual(rows[0]["bottlenecks"][0]["affected_runs"], 1)

    def test_no_data(self):
        self.assertTrue(inspect(dict(schema="wrenchkin-qa-v1"))["flags"])
        with self.assertRaises(ValueError):
            inspect({})


if __name__ == "__main__":
    unittest.main()
