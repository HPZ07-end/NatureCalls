"""Public room verification should survive transient GET failures."""
import importlib.util
import unittest
from http.client import RemoteDisconnected
from pathlib import Path
from unittest.mock import MagicMock, patch
from urllib.error import HTTPError

spec = importlib.util.spec_from_file_location("room_e2e", Path(__file__).resolve().parents[1] / "room_e2e.py")
room = importlib.util.module_from_spec(spec)
spec.loader.exec_module(room)


class BrokerReads(unittest.TestCase):
    url = "http://localhost/rooms/123"

    @patch("time.sleep")
    def test_disconnect_then_valid_response(self, sleep):
        response = MagicMock()
        response.__enter__.return_value = response
        response.status = 200
        response.read.return_value = b'{"ok":true}'
        with patch("urllib.request.urlopen", side_effect=[RemoteDisconnected(), response]):
            self.assertEqual(room.request(self.url), (200, {"ok": True}))
        sleep.assert_called_once_with(1)

    def test_does_not_retry_create_or_missing_room(self):
        for method, error in [("POST", RemoteDisconnected()),
                              ("GET", HTTPError(self.url, 404, "missing", {}, None))]:
            with patch("urllib.request.urlopen", side_effect=error) as send:
                with self.assertRaises(type(error)):
                    room.request(self.url, method)
                self.assertEqual(send.call_count, 1)
