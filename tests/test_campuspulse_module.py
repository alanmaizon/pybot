import io
import json
import os
import sys
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from unittest import mock
from urllib.error import HTTPError

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)

from bot.modules import campuspulse  # noqa: E402


COURSE_ID = "7f6d01e2-90e0-4b2b-a1ba-03f92430c124"


class JsonResponse:
    def __init__(self, value):
        self.body = json.dumps(value).encode("utf-8")

    def __enter__(self):
        return self

    def __exit__(self, *args):
        return None

    def read(self, size=-1):
        return self.body[:size]


class CampusPulseModuleTests(unittest.TestCase):
    def test_command_reports_only_aggregate_alert_counts(self):
        courses = JsonResponse([{"id": COURSE_ID, "code": "CS-SYN-101", "title": "Synthetic course"}])
        summary = JsonResponse({
            "counts": [
                {"ruleCode": "low-attendance", "status": "Open", "count": 1},
                {"ruleCode": "learning-inactivity", "status": "Open", "count": 1},
                {"ruleCode": "low-attendance", "status": "Resolved", "count": 1},
            ]
        })
        with mock.patch.dict(os.environ, {"CAMPUSPULSE_API_TOKEN": "test-token"}, clear=True):
            with mock.patch.object(campuspulse, "build_opener") as opener_factory:
                opener = opener_factory.return_value
                opener.open.side_effect = [courses, summary]
                reply = campuspulse.respond("CampusPulse alerts for cs-syn-101", {})

        self.assertEqual(
            reply,
            "CS-SYN-101: 2 open and 1 resolved engagement alerts "
            "(no recent activity: 1; low attendance: 1). "
            "These alerts are prompts for staff review.",
        )
        self.assertIsInstance(opener_factory.call_args.args[0], campuspulse._NoRedirectHandler)
        requests = [call.args[0] for call in opener.open.call_args_list]
        self.assertEqual(requests[0].full_url, "http://localhost:8080/api/courses")
        self.assertEqual(
            requests[1].full_url,
            "http://localhost:8080/api/courses/{}/alerts/summary".format(COURSE_ID),
        )
        for item in requests:
            self.assertEqual(item.get_method(), "GET")
            self.assertEqual(item.get_header("Authorization"), "Bearer test-token")

    def test_non_command_does_not_make_a_request(self):
        with mock.patch.object(campuspulse, "build_opener") as opener_factory:
            self.assertIsNone(campuspulse.respond("show me the course alerts", {}))
        opener_factory.assert_not_called()

    def test_missing_token_is_reported_without_request(self):
        with mock.patch.dict(os.environ, {}, clear=True):
            with mock.patch.object(campuspulse, "build_opener") as opener_factory:
                reply = campuspulse.respond("campuspulse alerts for CS-SYN-101", {})
        self.assertIn("CAMPUSPULSE_API_TOKEN", reply)
        opener_factory.assert_not_called()

    def test_invalid_summary_count_is_reported(self):
        courses = JsonResponse([{"id": COURSE_ID, "code": "CS-SYN-101"}])
        summary = JsonResponse({
            "counts": [{"ruleCode": "low-attendance", "status": "Open", "count": True}]
        })
        with mock.patch.dict(os.environ, {"CAMPUSPULSE_API_TOKEN": "test-token"}, clear=True):
            with mock.patch.object(campuspulse, "build_opener") as opener_factory:
                opener_factory.return_value.open.side_effect = [courses, summary]
                reply = campuspulse.respond("campuspulse alerts for CS-SYN-101", {})
        self.assertIn("invalid alert summary", reply)

    def test_remote_http_endpoint_is_rejected(self):
        env = {
            "CAMPUSPULSE_API_TOKEN": "test-token",
            "CAMPUSPULSE_API_URL": "http://api.example.test",
        }
        with mock.patch.dict(os.environ, env, clear=True):
            with mock.patch.object(campuspulse, "build_opener") as opener_factory:
                reply = campuspulse.respond("campuspulse alerts for CS-SYN-101", {})
        self.assertIn("Use HTTPS", reply)
        opener_factory.assert_not_called()

    def test_http_error_does_not_expose_upstream_body(self):
        error = HTTPError(
            "http://localhost:8080/api/courses",
            403,
            "Forbidden",
            None,
            io.BytesIO(b"private upstream detail"),
        )
        with mock.patch.dict(os.environ, {"CAMPUSPULSE_API_TOKEN": "test-token"}, clear=True):
            with mock.patch.object(campuspulse, "build_opener") as opener_factory:
                opener_factory.return_value.open.side_effect = error
                reply = campuspulse.respond("campuspulse alerts for CS-SYN-101", {})
        self.assertIn("Staff/Administrator", reply)
        self.assertNotIn("private upstream detail", reply)

    def test_redirect_is_rejected_without_forwarding_bearer_token(self):
        authorization_headers = []

        class CaptureHandler(BaseHTTPRequestHandler):
            def do_GET(self):
                authorization_headers.append(self.headers.get("Authorization"))
                self.send_response(200)
                self.end_headers()

            def log_message(self, format_string, *args):
                pass

        destination = ThreadingHTTPServer(("127.0.0.1", 0), CaptureHandler)
        destination_url = "http://127.0.0.1:{}/capture".format(destination.server_port)

        class RedirectHandler(BaseHTTPRequestHandler):
            def do_GET(self):
                self.send_response(302)
                self.send_header("Location", destination_url)
                self.end_headers()

            def log_message(self, format_string, *args):
                pass

        origin = ThreadingHTTPServer(("127.0.0.1", 0), RedirectHandler)
        threads = [
            threading.Thread(target=server.serve_forever, daemon=True)
            for server in (destination, origin)
        ]
        for thread in threads:
            thread.start()

        try:
            with mock.patch.dict(
                os.environ,
                {"NO_PROXY": "127.0.0.1,localhost", "no_proxy": "127.0.0.1,localhost"},
            ):
                with self.assertRaisesRegex(campuspulse.CampusPulseError, "HTTP 302"):
                    campuspulse._get_json(
                        "http://127.0.0.1:{}/start".format(origin.server_port),
                        "test-token",
                    )
        finally:
            for server in (origin, destination):
                server.shutdown()
                server.server_close()
            for thread in threads:
                thread.join(timeout=2)

        self.assertEqual(authorization_headers, [])

    def test_loopback_request_bypasses_environment_proxy(self):
        origin_authorization = []
        proxy_authorization = []
        body = json.dumps({"ok": True}).encode("utf-8")

        def handler_for(authorization_headers):
            class Handler(BaseHTTPRequestHandler):
                def do_GET(self):
                    authorization_headers.append(self.headers.get("Authorization"))
                    self.send_response(200)
                    self.send_header("Content-Length", str(len(body)))
                    self.end_headers()
                    self.wfile.write(body)

                def log_message(self, format_string, *args):
                    pass

            return Handler

        origin = ThreadingHTTPServer(("127.0.0.1", 0), handler_for(origin_authorization))
        proxy = ThreadingHTTPServer(("127.0.0.1", 0), handler_for(proxy_authorization))
        proxy_url = "http://127.0.0.1:{}".format(proxy.server_port)
        threads = [
            threading.Thread(target=server.serve_forever, daemon=True)
            for server in (origin, proxy)
        ]
        for thread in threads:
            thread.start()

        proxy_environment = {
            "HTTP_PROXY": proxy_url,
            "http_proxy": proxy_url,
            "ALL_PROXY": proxy_url,
            "all_proxy": proxy_url,
            "NO_PROXY": "",
            "no_proxy": "",
        }
        try:
            with mock.patch.dict(os.environ, proxy_environment):
                result = campuspulse._get_json(
                    "http://127.0.0.1:{}/api/courses".format(origin.server_port),
                    "test-token",
                )
        finally:
            for server in (origin, proxy):
                server.shutdown()
                server.server_close()
            for thread in threads:
                thread.join(timeout=2)

        self.assertEqual(result, {"ok": True})
        self.assertEqual(origin_authorization, ["Bearer test-token"])
        self.assertEqual(proxy_authorization, [])

    def test_runtime_routes_command_to_this_module(self):
        from bot import runtime

        courses = JsonResponse([{"id": COURSE_ID, "code": "CS-SYN-101"}])
        summary = JsonResponse({"counts": []})
        with mock.patch.dict(os.environ, {"CAMPUSPULSE_API_TOKEN": "test-token"}, clear=True):
            with mock.patch.object(campuspulse, "build_opener") as opener_factory:
                opener_factory.return_value.open.side_effect = [courses, summary]
                result = runtime.turn("campuspulse alerts for CS-SYN-101", {})
        self.assertEqual(result["module"], "campuspulse")
        self.assertIn("No engagement alerts", result["reply"])


if __name__ == "__main__":
    unittest.main()
