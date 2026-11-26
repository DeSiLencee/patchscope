"""Run Part 3 HTTP checks against a disposable local SQLite database."""
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile

from smoke import DLL, FULL, WEB, environment, fields, get, host, post

PERMISSIONS = FULL + ",ViewSoftwareInventory,ManageApplicationCatalog,ManageTargetVersions,ScanServers,ExportInventory"


def main():
    dotnet = shutil.which("dotnet")
    assert dotnet and DLL.exists(), "Build the Debug solution with .NET 10 first."
    temp = Path(tempfile.gettempdir()).resolve()
    with tempfile.TemporaryDirectory(prefix="patchscope-inventory-", dir=temp) as folder:
        storage = Path(folder) / "runtime"
        result = subprocess.run([dotnet, str(DLL)], cwd=WEB,
                                env=environment(storage, PERMISSIONS, environment_name="Production"),
                                capture_output=True, timeout=10)
        assert result.returncode == 1 and not storage.exists()

        with host(dotnet, storage, PERMISSIONS) as browser:
            assert "Not Scanned" in get(browser, "/inventory")
            catalog = get(browser, "/catalog")
            assert all(app in catalog for app in ("Oracle Java Runtime Environment", "Java Development Kit", "Google Chrome", "Microsoft Edge"))
            definition = {"Definition.Name": "Fictional Product", "Definition.Publisher": "Fictional Company",
                          "Definition.Category": "Other", "Definition.Strategy": "Numeric",
                          "Definition.RuleName": "Fictional Product", "Definition.RulePublisher": "Fictional Company",
                          "Definition.Source": "Uninstall64", "Definition.Architecture": "Any"}
            _, invalid = post(browser, "/catalog?handler=Save", {**definition, "Definition.ProductIdentifier": "C:/script.ps1"},
                              expected=200, referrer="/catalog?create=true")
            assert "literal product identifier" in invalid
            created, _ = post(browser, "/catalog?handler=Save", definition, referrer="/catalog?create=true")
            assert "Fictional Product" in get(browser, created)
            with sqlite3.connect(storage / "Data/patchscope.db") as database:
                jdk = database.execute("SELECT Id FROM ApplicationDefinitions WHERE Name = 'Java Development Kit'").fetchone()[0]
            catalog_jdk = f"/catalog?id={jdk}"
            version = fields(browser, catalog_jdk)["Target.Version"]
            post(browser, f"{catalog_jdk}&handler=Target", {
                "Target.Product": "Java Development Kit", "Target.Publisher": "Eclipse Adoptium",
                "Target.ReleaseTrack": "17", "Target.Architecture": "Any", "Target.RawVersion": "17.0.10+7",
                "Target.Version": version
            }, referrer=catalog_jdk)
            assert "17.0.10" in get(browser, catalog_jdk)

            for i in range(1, 9):
                post(browser, "/servers/edit", {"Input.Hostname": f"LAB-{i}", "Input.ManagementAddress": f"lab-{i}.example.invalid",
                                                "Input.DisplayName": f"Lab {i}", "Input.Environment": "Test"})

            inventory = f"/inventory?applicationId={jdk}"
            for server_id in (1, 2, 3, 4, 7, 8):
                last_scan, _ = post(browser, inventory + "&handler=Scan", {"SelectedIds": str(server_id)}, referrer=inventory)
            scan = get(browser, last_scan)
            assert "Access Denied" in scan and "Failed" in scan and "Simulation" in scan
            html = get(browser, inventory)
            for text in ("Multiple Versions Detected", "Not Installed", "Unreachable", "Access Denied",
                         "Below Target", "Target Match", "17.0.10", "21.0.2"):
                assert text in html, text
            server = get(browser, "/servers/3")
            assert all(text in server for text in ("Last successful scan", "Amazon Corretto", "Eclipse Adoptium", "Simulation"))
            assert "Inventory Scan Errors" in get(browser, "/")
            _, csv = post(browser, inventory + "&handler=Export", {}, expected=200, referrer=inventory)
            assert "LatestScanUtc" in csv and "Simulation" in csv and "Amazon Corretto" in csv
            assert "Inventory exported" in get(browser, "/history")
            assert "Java Development Kit" in get(browser, "/inventory/history?serverId=3")
            post(browser, inventory + "&handler=Scan", {"SelectedIds": "1"}, expected=400, csrf=False)

        with host(dotnet, storage, "ViewServers,ViewSoftwareInventory,ViewAuditLogs") as browser:
            assert "Multiple Versions Detected" in get(browser, inventory)
            assert "Amazon Corretto" in get(browser, "/servers/3")
            assert "Access Denied" in get(browser, last_scan)
            for path, payload in ((inventory + "&handler=Scan", {"SelectedIds": "1"}),
                                  (inventory + "&handler=Export", {}),
                                  ("/catalog?handler=Save", definition),
                                  (catalog_jdk + "&handler=Target", {})):
                post(browser, path, payload, expected=403, referrer=inventory)
            assert "Authorization denied" in get(browser, "/history")
            with sqlite3.connect(storage / "Data/patchscope.db") as database:
                assert database.execute("SELECT COUNT(*) FROM InventoryScans").fetchone()[0] == 6
                assert database.execute("SELECT COUNT(*) FROM Servers WHERE IsProtected = 1 AND Connectivity = 0").fetchone()[0] == 8

    print("PASS macOS inventory HTTP smoke: catalog, targets, distinct outcomes, versions, dashboard, details, history, export, authorization and persistence")


if __name__ == "__main__":
    main()
