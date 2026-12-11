"""Merge the backed-up TASK-10/12 fixture into a migrated staging SQLite database."""

import argparse
import decimal
import json
import sqlite3
import unicodedata
from pathlib import Path


LOOKUPS = {
    "AspNetRoles": "NormalizedName",
    "Departments": "NormalizedName",
    "DocumentCategories": "Code",
    "ProjectRoles": "Code",
}
RESOURCE_TABLES = (
    "ConstructionLogWorkforces",
    "ConstructionLogActivities",
    "ConstructionLogMaterials",
    "ConstructionLogEquipments",
    "MaterialTransactions",
)


def quote(name):
    return '"' + name.replace('"', '""') + '"'


def connect(path, readonly=False):
    db = sqlite3.connect(path.resolve().as_uri() + ("?mode=ro" if readonly else "?mode=rw"), uri=True)
    db.row_factory = sqlite3.Row
    db.create_function("cpms_normalize_name", 1, lambda x: unicodedata.normalize("NFC", x.strip()).upper(), deterministic=True)
    db.create_function("cpms_normalize_employee_code", 1, lambda x: x.strip().upper(), deterministic=True)
    db.create_function("cpms_compare_material_quantities", 2, compare, deterministic=True)
    db.create_function("cpms_valid_material_quantity", 1, lambda x: valid_number(x, "999999999999999.999", 3, True), deterministic=True)
    db.create_function("cpms_valid_task12_amount", 2, lambda x, zero: valid_number(x, "9999999999999999.99", 2, zero), deterministic=True)
    return db


def compare(a, b):
    a, b = decimal.Decimal(str(a)), decimal.Decimal(str(b))
    return (a > b) - (a < b)


def valid_number(value, maximum, scale, zero):
    try:
        number = decimal.Decimal(str(value))
        return number.is_finite() and (number >= 0 if zero else number > 0) and number <= decimal.Decimal(maximum) and number == round(number, scale)
    except decimal.InvalidOperation:
        return False


def dump_json(value):
    if isinstance(value, decimal.Decimal):
        return str(value)
    if isinstance(value, dict):
        return "{" + ",".join(json.dumps(k, ensure_ascii=False) + ":" + dump_json(v) for k, v in value.items()) + "}"
    if isinstance(value, list):
        return "[" + ",".join(dump_json(v) for v in value) + "]"
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"), allow_nan=False)


def remap_field(obj, field, table, maps):
    value = obj[field]
    if value is not None:
        obj[field] = maps[table][value]


def remap_snapshot(kind, payload, filters, maps):
    data = json.loads(payload, parse_float=decimal.Decimal)
    filter_data = json.loads(filters, parse_float=decimal.Decimal)
    filter_data["ProjectIds"] = [maps["Projects"][v] for v in filter_data["ProjectIds"]]
    for project in data["Projects"]:
        remap_field(project, "ProjectId", "Projects", maps)
        if kind == "Progress":
            for task in project["Report"]["Tasks"]:
                remap_field(task, "Id", "Tasks", maps)
        elif kind == "Quality":
            for report in (project["Internal"], project["Client"]):
                for incident in report["Incidents"]:
                    remap_field(incident, "Id", "Incidents", maps)
                for rfi in report["Rfis"]:
                    remap_field(rfi, "Id", "RfiRequests", maps)
                for inspection in report["Inspections"]:
                    remap_field(inspection, "TaskId", "Tasks", maps)
                    for entry in inspection["History"] + ([inspection["Latest"]] if inspection["Latest"] else []):
                        remap_field(entry, "Id", "InspectionRequests", maps)
        elif kind == "Resources":
            for report in (project["Internal"], project["Client"]):
                for row in report["Rows"]:
                    source_kind = row["SourceKind"]
                    if not isinstance(source_kind, int) or not 0 <= source_kind < len(RESOURCE_TABLES):
                        raise ValueError(f"Unknown resource source kind: {source_kind}")
                    remap_field(row, "SourceId", RESOURCE_TABLES[source_kind], maps)
                    remap_field(row, "LogId", "ConstructionLogs", maps)
                    remap_field(row, "ScopeTaskId", "Tasks", maps)
                    if row["ScopeLinkId"] is not None:
                        if source_kind not in (2, 3):
                            raise ValueError("Unexpected resource scope link")
                        remap_field(row, "ScopeLinkId", ("MaterialTransactions" if source_kind == 2 else "EquipmentAssignments"), maps)
                for assignment in report["EquipmentAssignments"]:
                    remap_field(assignment, "SourceId", "EquipmentAssignments", maps)
                    remap_field(assignment, "ScopeTaskId", "Tasks", maps)
        elif kind == "Cost":
            report, sources = project["Internal"], project["Sources"]
            remap_field(report, "ProjectId", "Projects", maps)
            for row in report["Maintenance"]:
                remap_field(row, "Id", "EquipmentMaintenanceLogs", maps)
            for row in report["WorkItems"]:
                remap_field(row, "Id", "WorkItems", maps)
                remap_field(row, "ParentId", "WorkItems", maps)
            for row in report["Expenses"]:
                remap_field(row, "Id", "ProjectExpenses", maps)
                remap_field(row, "WorkItemId", "WorkItems", maps)
                remap_field(row, "TaskId", "Tasks", maps)
            remap_field(sources, "BudgetId", "ProjectBudgetVersions", maps)
            for row in sources["InternalExpenses"] + sources["ConfirmedExpenses"]:
                remap_field(row, "Id", "ProjectExpenses", maps)
                remap_field(row, "TaskId", "Tasks", maps)
                remap_field(row, "WorkItemId", "WorkItems", maps)
                remap_field(row, "TaskWorkItemId", "WorkItems", maps)
            sources["WorkItemIds"] = [maps["WorkItems"][v] for v in sources["WorkItemIds"]]
            sources["MaintenanceIds"] = [maps["EquipmentMaintenanceLogs"][v] for v in sources["MaintenanceIds"]]
        else:
            raise ValueError(f"Unsupported report type: {kind}")
    return dump_json(data), dump_json(filter_data)


def table_info(db, table):
    return list(db.execute(f"PRAGMA table_info({quote(table)})"))


def run(source_path, target_path):
    if source_path.resolve() == target_path.resolve():
        raise ValueError("Source and destination must differ")
    source, target = connect(source_path, True), connect(target_path)
    try:
        tables = [r[0] for r in source.execute("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name")]
        dest_tables = {r[0] for r in target.execute("SELECT name FROM sqlite_master WHERE type='table'")}
        if not set(tables).issubset(dest_tables):
            raise ValueError("Destination schema is missing tables")
        if [tuple(r) for r in source.execute('SELECT * FROM "__EFMigrationsHistory" ORDER BY 1')] != [tuple(r) for r in target.execute('SELECT * FROM "__EFMigrationsHistory" ORDER BY 1')]:
            raise ValueError("Migration histories differ")
        for table in tables:
            if [tuple(x) for x in table_info(source, table)] != [tuple(x) for x in table_info(target, table)]:
                raise ValueError(f"Table schema differs: {table}")
        if target.execute("SELECT 1 FROM Projects WHERE ProjectCode IN ('PRJ-TASK10-UI','T12-UI-ACTIVE')").fetchone():
            raise ValueError("Fixture already present or project code collision; refusing to overwrite")
        maps, rows_by_table, pk_by_table = {}, {}, {}
        for table in tables:
            if table == "__EFMigrationsHistory":
                continue
            info = table_info(source, table)
            pk = sorted((r for r in info if r["pk"]), key=lambda r: r["pk"])
            rows = [dict(row) for row in source.execute(f"SELECT * FROM {quote(table)}")]
            rows_by_table[table], pk_by_table[table] = rows, pk
            if table in LOOKUPS:
                key = LOOKUPS[table]
                target_rows = {r[key]: dict(r) for r in target.execute(f"SELECT * FROM {quote(table)}")}
                mapping = {}
                for row in rows:
                    old = target_rows.get(row[key])
                    if old is None:
                        raise ValueError(f"Missing lookup {table}.{key}: {row[key]}")
                    ignored = {pk[0]["name"]}
                    if table == "AspNetRoles":
                        ignored.add("ConcurrencyStamp")
                    if any(row[k] != old[k] for k in row if k not in ignored):
                        raise ValueError(f"Conflicting lookup data in {table}: {row[key]}")
                    mapping[row[pk[0]["name"]]] = old[pk[0]["name"]]
                maps[table] = mapping
            elif len(pk) == 1 and pk[0]["type"].upper() == "INTEGER":
                key = pk[0]["name"]
                maximum = target.execute(f"SELECT COALESCE(MAX({quote(key)}),0) FROM {quote(table)}").fetchone()[0]
                maps[table] = {row[key]: maximum + i + 1 for i, row in enumerate(sorted(rows, key=lambda x: x[key]))}
            elif len(pk) == 1:
                key = pk[0]["name"]
                existing = {r[0] for r in target.execute(f"SELECT {quote(key)} FROM {quote(table)}")}
                if any(row[key] in existing for row in rows):
                    raise ValueError(f"String primary key collision in {table}")
                maps[table] = {row[key]: row[key] for row in rows}
            elif len(pk) != 2 or table != "AspNetUserRoles":
                if rows:
                    raise ValueError(f"Unsupported primary key in {table}")

        target.execute("PRAGMA foreign_keys=OFF")
        target.execute("BEGIN IMMEDIATE")
        triggers = [tuple(r) for r in target.execute("SELECT name,sql FROM sqlite_master WHERE type='trigger' ORDER BY name")]
        for name, _ in triggers:
            target.execute(f"DROP TRIGGER {quote(name)}")
        for table, rows in rows_by_table.items():
            if table in LOOKUPS or not rows:
                continue
            pk = pk_by_table[table]
            fks = list(source.execute(f"PRAGMA foreign_key_list({quote(table)})"))
            for row in rows:
                if len(pk) == 1:
                    key = pk[0]["name"]
                    row[key] = maps[table][row[key]]
                for fk in fks:
                    col, referenced = fk["from"], fk["table"]
                    if row[col] is not None:
                        if referenced not in maps or row[col] not in maps[referenced]:
                            raise ValueError(f"Missing mapping: {table}.{col} -> {referenced}")
                        row[col] = maps[referenced][row[col]]
                if table == "ReportSnapshots":
                    row["PayloadJson"], row["FilterCriteriaJson"] = remap_snapshot(
                        row["ReportType"], row["PayloadJson"], row["FilterCriteriaJson"], maps)
                if table == "ConstructionLogHistories" and row["SnapshotJson"]:
                    obj = json.loads(row["SnapshotJson"], parse_float=decimal.Decimal)
                    if set(obj) == {"Before", "After"}:
                        for item in (obj["Before"], obj["After"]):
                            if item is not None:
                                remap_field(item, "ProjectId", "Projects", maps)
                                remap_field(item, "EquipmentId", "Equipment", maps)
                        row["SnapshotJson"] = dump_json(obj)
                    elif set(obj) != {"Seed", "Status"} or obj["Seed"] != "TASK10-UI":
                        raise ValueError("Unexpected construction log history payload")
                columns = list(row)
                target.execute(f"INSERT INTO {quote(table)} ({','.join(map(quote, columns))}) VALUES ({','.join('?' for _ in columns)})", list(row.values()))
        for _, sql in triggers:
            target.execute(sql)
        violations = target.execute("PRAGMA foreign_key_check").fetchall()
        if violations:
            raise ValueError(f"Foreign key violations: {len(violations)}")
        integrity = target.execute("PRAGMA integrity_check").fetchall()
        if [r[0] for r in integrity] != ["ok"]:
            raise ValueError(f"Integrity check failed: {integrity}")
        target.commit()
        print(f"Merged {sum(map(len, rows_by_table.values()))} source rows; {len(triggers)} triggers restored; foreign keys and integrity OK")
        for table in ("Projects", "AspNetUsers", "ConstructionLogs", "ReportSnapshots"):
            if table in rows_by_table:
                print(table, len(rows_by_table[table]))
    finally:
        target.close()
        source.close()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("staging", type=Path)
    args = parser.parse_args()
    if args.staging.name != "task12-consolidation-staging.db":
        raise ValueError("Only a dedicated staging database may be modified")
    run(args.source, args.staging)
