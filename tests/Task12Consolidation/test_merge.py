import json
import sqlite3
import tempfile
import unittest
from contextlib import closing
from pathlib import Path

from merge import remap_snapshot, run


class SnapshotMappingTests(unittest.TestCase):
    def test_quality_maps_only_identifiers_in_both_copies(self):
        report = {"Incidents": [{"Id": 1, "Title": "public"}], "Rfis": [{"Id": 2}],
                  "Inspections": [{"TaskId": 3, "Latest": {"Id": 4}, "History": [{"Id": 4}]}]}
        payload = {"Projects": [{"ProjectId": 5, "Internal": report, "Client": report}]}
        maps = {"Projects": {5: 105}, "Incidents": {1: 101}, "RfiRequests": {2: 102},
                "Tasks": {3: 103}, "InspectionRequests": {4: 104}}
        result, filters = remap_snapshot("Quality", json.dumps(payload), '{"ProjectIds":[5]}', maps)
        project = json.loads(result)["Projects"][0]
        self.assertEqual(json.loads(filters)["ProjectIds"], [105])
        self.assertEqual(project["ProjectId"], 105)
        for item in (project["Internal"], project["Client"]):
            self.assertEqual(item["Incidents"], [{"Id": 101, "Title": "public"}])
            self.assertEqual(item["Rfis"][0]["Id"], 102)
            self.assertEqual(item["Inspections"][0]["TaskId"], 103)
            self.assertEqual(item["Inspections"][0]["History"][0]["Id"], 104)
            self.assertEqual(item["Inspections"][0]["Latest"]["Id"], 104)

    def test_resource_maps_kind_specific_sources_and_keeps_totals(self):
        rows = [{"SourceKind": i, "SourceId": 1, "LogId": None if i == 4 else 2,
                 "ScopeTaskId": None if i == 0 else 3,
                 "ScopeLinkId": 4 if i in (2, 3) else None} for i in range(5)]
        report = {"Rows": rows, "Totals": [{"Quantity": 9999999999999999.99}],
                  "EquipmentAssignments": [{"SourceId": 4, "ScopeTaskId": 3}]}
        maps = {"Projects": {5: 105}, "ConstructionLogs": {2: 102}, "Tasks": {3: 103},
                "EquipmentAssignments": {4: 104}, "MaterialTransactions": {1: 205, 4: 204}}
        for i, table in enumerate(("ConstructionLogWorkforces", "ConstructionLogActivities",
                                   "ConstructionLogMaterials", "ConstructionLogEquipments")):
            maps[table] = {1: 201 + i}
        result, _ = remap_snapshot("Resources", json.dumps({"Projects": [
            {"ProjectId": 5, "Internal": report, "Client": report}]}), '{"ProjectIds":[5]}', maps)
        r = json.loads(result)["Projects"][0]["Internal"]
        self.assertEqual([x["SourceId"] for x in r["Rows"]], [201, 202, 203, 204, 205])
        self.assertEqual(r["Rows"][2]["ScopeLinkId"], 204)
        self.assertEqual(r["Rows"][3]["ScopeLinkId"], 104)
        self.assertEqual(r["EquipmentAssignments"][0]["SourceId"], 104)
        self.assertEqual(r["Totals"], report["Totals"])

    def test_cost_maps_sources_and_preserves_exact_decimal(self):
        payload = ('{"Projects":[{"ProjectId":1,"Internal":{"ProjectId":1,'
                   '"Maintenance":[{"Id":2}],"WorkItems":[{"Id":3,"ParentId":null}],'
                   '"Expenses":[{"Id":4,"WorkItemId":3,"TaskId":5}],'
                   '"ConfirmedToCutoff":9999999999999999.99},'
                   '"Client":{"ConfirmedToCutoff":9999999999999999.99},'
                   '"Sources":{"BudgetId":6,"InternalExpenses":[{"Id":4,"TaskId":5,'
                   '"WorkItemId":3,"TaskWorkItemId":3}],"ConfirmedExpenses":[],'
                   '"WorkItemIds":[3],"MaintenanceIds":[2]}}]}')
        maps = {"Projects": {1: 11}, "EquipmentMaintenanceLogs": {2: 12},
                "WorkItems": {3: 13}, "ProjectExpenses": {4: 14}, "Tasks": {5: 15},
                "ProjectBudgetVersions": {6: 16}}
        result, _ = remap_snapshot("Cost", payload, '{"ProjectIds":[1]}', maps)
        self.assertEqual(result.count("9999999999999999.99"), 2)
        project = json.loads(result)["Projects"][0]
        self.assertEqual(project["Sources"]["InternalExpenses"][0]["TaskWorkItemId"], 13)
        self.assertEqual(project["Sources"]["BudgetId"], 16)

    def test_unknown_resource_kind_is_rejected(self):
        report = {"Rows": [{"SourceKind": 9}], "EquipmentAssignments": []}
        payload = json.dumps({"Projects": [{"ProjectId": 1, "Internal": report, "Client": report}]})
        with self.assertRaisesRegex(ValueError, "Unknown resource"):
            remap_snapshot("Resources", payload, '{"ProjectIds":[1]}', {"Projects": {1: 2}})


class TransactionTests(unittest.TestCase):
    def test_merge_remaps_project_and_task_and_refuses_duplicate(self):
        with tempfile.TemporaryDirectory() as directory:
            source, target = Path(directory) / "source.db", Path(directory) / "target.db"
            for path, code in ((source, "PRJ-TASK10-UI"), (target, "existing")):
                with closing(sqlite3.connect(path)) as db, db:
                    db.executescript('CREATE TABLE "__EFMigrationsHistory" (MigrationId TEXT PRIMARY KEY);'
                                     'INSERT INTO "__EFMigrationsHistory" VALUES (\'v1\');'
                                     'CREATE TABLE Projects (Id INTEGER PRIMARY KEY, ProjectCode TEXT UNIQUE);'
                                     'CREATE TABLE Tasks (Id INTEGER PRIMARY KEY, ProjectId INTEGER REFERENCES Projects(Id));')
                    db.execute("INSERT INTO Projects VALUES(1,?)", (code,))
                    db.execute("INSERT INTO Tasks VALUES(1,1)")
            run(source, target)
            with closing(sqlite3.connect(target)) as db:
                self.assertEqual(db.execute("SELECT * FROM Projects ORDER BY Id").fetchall(),
                                 [(1, "existing"), (2, "PRJ-TASK10-UI")])
                self.assertEqual(db.execute("SELECT * FROM Tasks ORDER BY Id").fetchall(), [(1, 1), (2, 2)])
                self.assertEqual(db.execute("PRAGMA foreign_key_check").fetchall(), [])
            with self.assertRaisesRegex(ValueError, "already present"):
                run(source, target)
            with closing(sqlite3.connect(target)) as db:
                self.assertEqual(db.execute("SELECT count(*) FROM Projects").fetchone()[0], 2)

    def test_collision_rolls_back_without_modifying_destination(self):
        with tempfile.TemporaryDirectory() as directory:
            source, target = Path(directory) / "source.db", Path(directory) / "target.db"
            for path, code in ((source, "source"), (target, "existing")):
                with closing(sqlite3.connect(path)) as db, db:
                    db.executescript('CREATE TABLE "__EFMigrationsHistory" (MigrationId TEXT PRIMARY KEY);'
                                     'INSERT INTO "__EFMigrationsHistory" VALUES (\'v1\');'
                                     'CREATE TABLE Projects (Id INTEGER PRIMARY KEY, ProjectCode TEXT UNIQUE);'
                                     'CREATE TABLE Tasks (Id INTEGER PRIMARY KEY, ProjectId INTEGER REFERENCES Projects(Id), Title TEXT UNIQUE);')
                    db.execute("INSERT INTO Projects VALUES(1,?)", (code,))
                    db.execute("INSERT INTO Tasks VALUES(1,1,'same title')")
            with self.assertRaises(sqlite3.IntegrityError):
                run(source, target)
            with closing(sqlite3.connect(target)) as db:
                self.assertEqual(db.execute("SELECT * FROM Projects").fetchall(), [(1, "existing")])
                self.assertEqual(db.execute("SELECT * FROM Tasks").fetchall(), [(1, 1, "same title")])


if __name__ == "__main__":
    unittest.main()
