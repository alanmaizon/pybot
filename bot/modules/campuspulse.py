"""Read-only, aggregate alert summaries from a CampusPulse API."""
import json
import os
import re
import uuid
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener

PRIORITY = 8500
TIMEOUT_SECONDS = 5
MAX_RESPONSE_BYTES = 5 * 1024 * 1024
COMMAND = re.compile(
    r"\s*campuspulse\s+alerts?\s+for\s+([A-Za-z0-9][A-Za-z0-9._-]{0,19})\s*[?.!]*\s*",
    re.IGNORECASE,
)
RULE_NAMES = {
    "low-attendance": "low attendance",
    "learning-inactivity": "no recent activity",
}


class CampusPulseError(Exception):
    """A safe message suitable for returning in the chat."""


class _NoRedirectHandler(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def respond(text, memory):
    match = COMMAND.fullmatch(text or "")
    if match is None:
        return None

    token = os.environ.get("CAMPUSPULSE_API_TOKEN", "").strip()
    if not token:
        return "Set CAMPUSPULSE_API_TOKEN to a CampusPulse Staff or Administrator token first."
    if not token.isascii() or "\r" in token or "\n" in token:
        return "CAMPUSPULSE_API_TOKEN must contain a valid bearer token."

    try:
        api_base = _api_base(os.environ.get("CAMPUSPULSE_API_URL", "http://localhost:8080"))
        course_code = match.group(1)
        courses = _get_json(api_base + "/api/courses", token)
        if not isinstance(courses, list):
            raise CampusPulseError("CampusPulse returned an invalid courses response.")

        course = next(
            (
                item for item in courses
                if isinstance(item, dict)
                and isinstance(item.get("code"), str)
                and item["code"].casefold() == course_code.casefold()
            ),
            None,
        )
        if course is None:
            return "I couldn't find that course code in CampusPulse."

        try:
            course_id = str(uuid.UUID(str(course["id"])))
        except (KeyError, ValueError, TypeError, AttributeError):
            raise CampusPulseError("CampusPulse returned an invalid course record.")

        summary = _get_json(api_base + "/api/courses/" + course_id + "/alerts/summary", token)
        counts = summary.get("counts") if isinstance(summary, dict) else None
        if not isinstance(counts, list) or not all(
            isinstance(item, dict)
            and isinstance(item.get("ruleCode"), str)
            and isinstance(item.get("status"), str)
            and item["status"].casefold() in ("open", "resolved")
            and isinstance(item.get("count"), int)
            and not isinstance(item["count"], bool)
            and item["count"] > 0
            for item in counts
        ):
            raise CampusPulseError("CampusPulse returned an invalid alert summary.")

        return _summarize(course["code"], counts)
    except CampusPulseError as error:
        return str(error)


def _api_base(value):
    if not isinstance(value, str) or not value or any(ord(character) <= 32 for character in value):
        raise CampusPulseError("CAMPUSPULSE_API_URL must be a valid API base URL.")

    try:
        parts = urlsplit(value)
        port = parts.port
    except (AttributeError, TypeError, ValueError):
        raise CampusPulseError("CAMPUSPULSE_API_URL must be a valid API base URL.")

    if (
        parts.scheme not in ("http", "https")
        or not parts.hostname
        or parts.username
        or parts.password
        or parts.query
        or parts.fragment
    ):
        raise CampusPulseError("CAMPUSPULSE_API_URL must be an HTTP(S) API base URL.")

    if parts.scheme != "https" and parts.hostname.casefold() not in ("localhost", "127.0.0.1", "::1"):
        raise CampusPulseError("Use HTTPS for CampusPulse URLs outside localhost.")

    if port is not None and not 1 <= port <= 65535:
        raise CampusPulseError("CAMPUSPULSE_API_URL has an invalid port.")

    return value.rstrip("/")


def _get_json(url, token):
    request = Request(
        url,
        headers={
            "Accept": "application/json",
            "Authorization": "Bearer " + token,
        },
        method="GET",
    )
    try:
        handlers = [_NoRedirectHandler()]
        hostname = urlsplit(url).hostname
        if hostname and hostname.casefold() in ("localhost", "127.0.0.1", "::1"):
            handlers.append(ProxyHandler({}))
        opener = build_opener(*handlers)
        with opener.open(request, timeout=TIMEOUT_SECONDS) as response:
            body = response.read(MAX_RESPONSE_BYTES + 1)
    except HTTPError as error:
        status = error.code
        error.close()
        if status in (401, 403):
            raise CampusPulseError(
                "CampusPulse rejected the configured token or its Staff/Administrator role."
            )
        if status == 404:
            raise CampusPulseError("I couldn't find that course code in CampusPulse.")
        if status == 429:
            raise CampusPulseError("CampusPulse is rate limiting requests; try again shortly.")
        if status >= 500:
            raise CampusPulseError("CampusPulse is temporarily unavailable.")
        raise CampusPulseError("CampusPulse returned HTTP {}.".format(status))
    except (URLError, TimeoutError, OSError):
        raise CampusPulseError("I couldn't reach CampusPulse. Check its URL and try again.")

    if len(body) > MAX_RESPONSE_BYTES:
        raise CampusPulseError("CampusPulse returned too much data to summarize safely.")

    try:
        return json.loads(body.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError):
        raise CampusPulseError("CampusPulse returned an invalid JSON response.")


def _summarize(course_code, counts):
    open_by_rule = {}
    resolved_count = 0
    for item in counts:
        if item["status"].casefold() == "open":
            rule = item["ruleCode"]
            open_by_rule[rule] = open_by_rule.get(rule, 0) + item["count"]
        else:
            resolved_count += item["count"]

    open_count = sum(open_by_rule.values())
    if open_count == 0 and resolved_count == 0:
        return "No engagement alerts are recorded for {}.".format(course_code)

    summary = "{}: {} open and {} resolved engagement alerts".format(
        course_code,
        open_count,
        resolved_count,
    )
    details = [
        "{}: {}".format(RULE_NAMES.get(rule, rule), count)
        for rule, count in sorted(open_by_rule.items())
    ]
    if details:
        summary += " (" + "; ".join(details) + ")"
    return summary + ". These alerts are prompts for staff review."
