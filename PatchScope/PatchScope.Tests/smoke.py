"""Exercise the built Web host over loopback using a disposable SQLite database."""

import contextlib
import http.cookiejar
from html.parser import HTMLParser
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode
from urllib.request import HTTPCookieProcessor, HTTPRedirectHandler, ProxyHandler, Request, build_opener

ROOT = Path(__file__).resolve().parents[1]
WEB = ROOT / "PatchScope.Web"
DLL = WEB / "bin/Debug/net10.0/PatchScope.Web.dll"
URL = "http://127.0.0.1:5080"
FULL = "ViewServers,ManageServers,ManageServerGroups,ManageProtection,ViewAuditLogs,ImportServers"
HEADER = "Hostname,ManagementAddress,DisplayName,Environment,Group,Description\r\n"


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


class InputParser(HTMLParser):
    def __init__(self, html):
        super().__init__()
        self.inputs = {}
        self.feed(html)

    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if tag == "input" and values.get("name") and "value" in values:
            self.inputs[values["name"]] = values["value"]


def make_browser():
    return build_opener(ProxyHandler({}), NoRedirect(), HTTPCookieProcessor(http.cookiejar.CookieJar()))


def request(browser, path, data=None, headers=None):
    req = Request(URL + path, data=data, headers=headers or {})
    try:
        with browser.open(req, timeout=3) as response:
            return response.status, response.headers, response.read().decode()
    except HTTPError as error:
        return error.code, error.headers, error.read().decode()


def get(browser, path, expected=200):
    status, _, body = request(browser, path)
    assert status == expected, (path, status, body[:300])
    return body


def fields(browser, path):
    return InputParser(get(browser, path)).inputs


def post(browser, path, values, expected=302, referrer=None, csrf=True):
    data = dict(values)
    if csrf:
        data["__RequestVerificationToken"] = fields(browser, referrer or path)["__RequestVerificationToken"]
    status, headers, body = request(browser, path, urlencode(data).encode(),
                                    {"Content-Type": "application/x-www-form-urlencoded"})
    assert status == expected, (path, status, body[:300])
    return headers.get("Location"), body


def preview(browser, csv, expected=200):
    token = fields(browser, "/servers/import")["__RequestVerificationToken"]
    boundary = "patchscope-test-boundary"
    body = (
        f"--{boundary}\r\nContent-Disposition: form-data; name=\"__RequestVerificationToken\"\r\n\r\n"
        f"{token}\r\n--{boundary}\r\n"
        f"Content-Disposition: form-data; name=\"FileUpload\"; filename=\"servers.csv\"\r\n"
        f"Content-Type: text/csv\r\n\r\n{csv}\r\n--{boundary}--\r\n"
    ).encode("utf-8")
    status, _, html = request(browser, "/servers/import?handler=Preview", body,
                             {"Content-Type": f"multipart/form-data; boundary={boundary}"})
    assert status == expected, (status, html[:300])
    return html, InputParser(html).inputs


def environment(storage, permissions, mode="Simulation", environment_name="Development"):
    return {**os.environ, "DOTNET_ENVIRONMENT": environment_name, "PatchScope__Mode": mode,
            "PatchScope__SimulationIdentity": "smoke-operator", "PatchScope__SimulationPermissions": permissions,
            "PatchScope__StorageRoot": str(storage), "PatchScope__SeedSamples": "false",
            "ASPNETCORE_URLS": "http://0.0.0.0:5099"}


@contextlib.contextmanager
def host(dotnet, storage, permissions):
    process = subprocess.Popen([dotnet, str(DLL)], cwd=WEB, env=environment(storage, permissions),
                               stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    try:
        browser = make_browser()
        deadline = time.monotonic() + 15
        while time.monotonic() < deadline and process.poll() is None:
            try:
                assert request(browser, "/")[0] == 200
                break
            except URLError:
                time.sleep(.1)
        else:
            raise AssertionError("Web did not start on IPv4 loopback.")
        yield browser
    finally:
        if process.poll() is None:
            process.terminate()
        output, _ = process.communicate(timeout=10)
        assert process.returncode == 0, output


def main():
    dotnet = shutil.which("dotnet")
    assert dotnet and DLL.exists(), "Build the solution with the .NET 10 SDK first."
    temp_root = Path(tempfile.gettempdir()).resolve()
    with tempfile.TemporaryDirectory(prefix="patchscope-part2-", dir=temp_root) as folder:
        storage = Path(folder) / "runtime"
        command = [dotnet, str(DLL)]
        environment_missing_actor = environment(storage, FULL)
        del environment_missing_actor["PatchScope__SimulationIdentity"]
        for rejected in (environment(storage, FULL, environment_name="Production"),
                         environment(storage, FULL, mode="Production"), environment_missing_actor):
            result = subprocess.run(command, cwd=WEB, env=rejected, capture_output=True, timeout=10)
            assert result.returncode == 1 and not storage.exists()

        with host(dotnet, storage, FULL) as browser:
            dashboard = get(browser, "/")
            for text in ("Simulation Mode", "Infrastructure Overview", "Deployment Overview",
                         "Recent Activity", "System Status", "Quick Actions", "Not scanned", "Not implemented"):
                assert text in dashboard, text
            assert request(browser, "/", headers={"Host": "untrusted.example.invalid"})[0] == 400
            get(browser, "/css/site.css")
            get(browser, "/lib/bootstrap/bootstrap.min.css")

            post(browser, "/groups", {"Input.Name": "Test Servers"})
            assert "Test Servers" in get(browser, "/groups")
            with sqlite3.connect(storage / "Data/patchscope.db") as database:
                group_id, group_version = database.execute(
                    "SELECT Id, Version FROM ServerGroups WHERE Name = 'Test Servers'").fetchone()
            post(browser, f"/groups/{group_id}", {"Input.Name": "Test Servers", "Input.Description": "Lab group",
                                                "Input.Version": group_version})
            with sqlite3.connect(storage / "Data/patchscope.db") as database:
                group_version = database.execute("SELECT Version FROM ServerGroups WHERE Id = ?", (group_id,)).fetchone()[0]
            server_data = {"Input.Hostname": "LAB-APP-01", "Input.ManagementAddress": "LAB-APP-01.example.invalid.",
                           "Input.DisplayName": "Smoke App", "Input.Environment": "Test",
                           "Input.GroupId": group_id, "Input.IsProtected": "false"}
            post(browser, "/servers/edit", server_data, 400, csrf=False)
            _, invalid = post(browser, "/servers/edit", {**server_data, "Input.ManagementAddress": "https://example.invalid"}, 200)
            assert "fully qualified DNS name" in invalid
            details, _ = post(browser, "/servers/edit", server_data)
            assert details and details.startswith("/servers/")
            assert "Protected" in get(browser, details)
            _, duplicate = post(browser, "/servers/edit", server_data, 200)
            assert "already registered" in duplicate

            edit = f"/servers/edit/{details.rsplit('/', 1)[-1]}"
            version = fields(browser, edit)["Input.Version"]
            post(browser, edit, {**server_data, "Input.DisplayName": "Smoke App Edited", "Input.Version": version})
            assert "Smoke App Edited" in get(browser, details)
            assert "Smoke App Edited" in get(browser, "/servers?protected=true&search=Smoke&environment=Test")
            _, stale = post(browser, edit, {**server_data, "Input.Version": version}, 200)
            assert "changed" in stale
            _, occupied = post(browser, f"/groups/{group_id}?handler=Remove", {"version": group_version},
                               200, referrer="/groups")
            assert "Move servers out" in occupied

            protection = details + "/protection"
            version = fields(browser, protection)["Input.Version"]
            change = {"Input.Version": version, "Input.Protect": "false", "Input.Confirmed": "true"}
            _, blank = post(browser, protection, change, 200)
            assert "reason and confirm" in blank
            post(browser, protection, {**change, "Input.Reason": "Approved lab test"})
            assert "Protection removed" in get(browser, details)
            version = fields(browser, protection)["Input.Version"]
            post(browser, protection, {"Input.Version": version, "Input.Protect": "true"})

            assert HEADER.strip() in get(browser, "/servers/import?handler=Template")
            rejected, _ = preview(browser, "not,the,expected,header")
            assert "header must match" in rejected
            html, form = preview(browser, HEADER +
                'LAB-WEB-01,lab-web-01.example.invalid,"Lab, Web",Test,Test Servers,\r\n'
                'DUP,lab-web-01.example.invalid,Duplicate,Test,,\r\n'
                'BAD,https://example.invalid,Invalid,Test,,')
            assert "Duplicate management address" in html and "Lab, Web" in html
            commit = {"previewToken": form["previewToken"], "confirmed": "true",
                      "Input.ManagementAddress": "https://tampered.example.invalid"}
            _, foreign = post(make_browser(), "/servers/import?handler=Commit", commit, 200, referrer="/servers/import")
            assert "from this browser session" in foreign
            post(browser, "/servers/import?handler=Commit", commit, referrer="/servers/import")
            assert "Imported 1 protected server" in get(browser, "/servers/import")
            assert "Lab, Web" in get(browser, "/servers?protected=true")
            history = get(browser, "/history")
            for text in ("Server edited", "Group created", "Protection removed", "CSV imported"):
                assert text in history, text

            availability = details + "/availability"
            version = fields(browser, availability)["Version"]
            post(browser, availability, {"Version": version, "Archive": "true", "Confirm": "true"})
            assert "Smoke App Edited" not in get(browser, "/servers")
            assert "Smoke App Edited" in get(browser, "/servers?archived=true")
            assert "Server archived" in get(browser, details)

        with host(dotnet, storage, "ViewServers,ViewAuditLogs") as browser:
            assert "Lab, Web" in get(browser, "/servers")
            assert "Server archived" in get(browser, details)
            get(browser, edit, 403)
            for path in (edit, protection, "/servers/import?handler=Commit", "/groups"):
                status, _, _ = request(browser, path, b"", {
                    "Content-Type": "application/x-www-form-urlencoded",
                    "X-PatchScope-Role": "ManageProtection",
                    "Cookie": "permission=ManageProtection",
                })
                assert status == 403, (path, status)
            assert "Authorization denied" in get(browser, "/history")
            assert "Lab, Web" in get(browser, "/servers")

    print("PASS macOS Web smoke: dashboard, CRUD workflows, CSV session and validation, audit, persistence, and denied requests")


if __name__ == "__main__":
    main()
