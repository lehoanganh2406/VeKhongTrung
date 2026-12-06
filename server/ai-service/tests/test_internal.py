"""Endpoint nội bộ: gửi email (SMTP giả / Brevo giả) và xóa file người dùng — không cần model."""
import json

import pytest
from fastapi.testclient import TestClient

from app import mailer, main


@pytest.fixture()
def client(monkeypatch):
    monkeypatch.setenv("INTERNAL_TOKEN", "secret-test")
    monkeypatch.delenv("ARCHIVE_S3_BUCKET", raising=False)
    return TestClient(main.app)


class FakeSMTP:
    sent = []

    def __init__(self, host, port, timeout=10):
        self.host, self.port = host, port

    def __enter__(self):
        return self

    def __exit__(self, *a):
        return False

    def starttls(self):
        pass

    def login(self, u, p):
        pass

    def send_message(self, msg):
        FakeSMTP.sent.append(msg)


def test_mail_requires_token(client):
    r = client.post("/internal/mail", json={"to": "a@b.vn", "subject": "x", "text": "y"})
    assert r.status_code == 401
    r = client.post("/internal/mail", json={"to": "a@b.vn", "subject": "x", "text": "y"}, headers={"X-Internal-Token": "sai"})
    assert r.status_code == 401


def test_mail_sends_via_smtp(client, monkeypatch):
    monkeypatch.setenv("SMTP_HOST", "mailpit")
    monkeypatch.setenv("SMTP_PORT", "1025")
    monkeypatch.setenv("SMTP_TLS", "none")
    FakeSMTP.sent.clear()
    monkeypatch.setattr(mailer.smtplib, "SMTP", FakeSMTP)
    r = client.post("/internal/mail", json={"to": "be@nha.vn", "subject": "Mã đặt lại", "text": "Mã: 123456"},
                    headers={"X-Internal-Token": "secret-test"})
    assert r.status_code == 200 and r.json()["sent"]
    assert len(FakeSMTP.sent) == 1 and FakeSMTP.sent[0]["To"] == "be@nha.vn"


def test_mail_sends_via_brevo_api(client, monkeypatch):
    monkeypatch.setenv("BREVO_API_KEY", "xkeysib-test")
    monkeypatch.setenv("SMTP_FROM", "Lop Ve <gv@gmail.com>")
    sent = []

    class Resp:
        status = 201
        def __enter__(self): return self
        def __exit__(self, *a): return False

    def fake_urlopen(req, timeout=10):
        sent.append((req.full_url, req.get_header("Api-key"), json.loads(req.data)))
        return Resp()

    monkeypatch.setattr(mailer.urllib.request, "urlopen", fake_urlopen)
    r = client.post("/internal/mail", json={"to": "be@nha.vn", "subject": "Mã đặt lại", "text": "Mã: 123456"},
                    headers={"X-Internal-Token": "secret-test"})
    assert r.status_code == 200 and r.json()["sent"]
    url, key, body = sent[0]
    assert url == mailer.BREVO_URL and key == "xkeysib-test"
    assert body["sender"] == {"name": "Lop Ve", "email": "gv@gmail.com"} and body["to"] == [{"email": "be@nha.vn"}]


def test_mail_without_smtp_config_is_502(client, monkeypatch):
    monkeypatch.delenv("SMTP_HOST", raising=False)
    r = client.post("/internal/mail", json={"to": "be@nha.vn", "subject": "x", "text": "y"},
                    headers={"X-Internal-Token": "secret-test"})
    assert r.status_code == 502


def test_mail_rejects_bad_address(client):
    r = client.post("/internal/mail", json={"to": "khong-phai-email", "subject": "x", "text": "y"},
                    headers={"X-Internal-Token": "secret-test"})
    assert r.status_code == 422


def test_delete_user_files_without_s3(client):
    r = client.delete("/internal/user/abc-123/files", headers={"X-Internal-Token": "secret-test"})
    assert r.status_code == 200 and r.json()["deleted"] == 0
    r = client.delete("/internal/user/..%2Fx/files", headers={"X-Internal-Token": "secret-test"})
    assert r.status_code in (404, 422)
