import unittest
import urllib.error
from unittest.mock import MagicMock, patch

from check_release_cors import verify_release_cors


URL = "https://example.com/latest.json"
ORIGIN = "https://website.example.com"


def response(headers):
    result = MagicMock()
    result.__enter__.return_value.headers = headers
    return result


def http_error(status):
    return urllib.error.HTTPError(URL, status, "failure", {}, None)


class ReleaseCorsTests(unittest.TestCase):
    @patch("check_release_cors.time.sleep")
    @patch("check_release_cors.urllib.request.urlopen")
    def test_retries_403_then_checks_manifest(self, open_url, sleep):
        open_url.side_effect = [
            http_error(403),
            response({
                "Access-Control-Allow-Origin": ORIGIN,
                "Access-Control-Allow-Methods": "GET",
                "Access-Control-Allow-Headers": "cache-control,pragma",
            }),
            response({"Access-Control-Allow-Origin": ORIGIN}),
        ]
        verify_release_cors(URL, ORIGIN)
        self.assertEqual(open_url.call_count, 3)
        self.assertEqual(open_url.call_args_list[0].args[0].method, "OPTIONS")
        self.assertEqual(open_url.call_args_list[2].args[0].get_method(), "GET")
        sleep.assert_called_once_with(5)

    @patch("check_release_cors.time.sleep")
    @patch("check_release_cors.urllib.request.urlopen")
    def test_persistent_403_fails_after_bounded_retries(self, open_url, sleep):
        open_url.side_effect = http_error(403)
        with self.assertRaises(urllib.error.HTTPError):
            verify_release_cors(URL, ORIGIN)
        self.assertEqual(open_url.call_count, 10)
        self.assertEqual(sleep.call_count, 9)

    @patch("check_release_cors.time.sleep")
    @patch("check_release_cors.urllib.request.urlopen")
    def test_other_http_errors_are_not_retried(self, open_url, sleep):
        open_url.side_effect = http_error(500)
        with self.assertRaises(urllib.error.HTTPError):
            verify_release_cors(URL, ORIGIN)
        open_url.assert_called_once()
        sleep.assert_not_called()


if __name__ == "__main__":
    unittest.main()
