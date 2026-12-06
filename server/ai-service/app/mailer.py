"""
Gửi email (dùng cho mã quên mật khẩu). Hai cách, cấu hình qua biến môi trường:
  1) BREVO_API_KEY (+ SMTP_FROM): gửi qua HTTP API của Brevo (cổng 443). Dùng trên cloud chặn cổng SMTP
     (vd. Render gói free chặn 25/465/587). SMTP_FROM phải là địa chỉ đã xác minh trong Brevo (Senders).
  2) SMTP_HOST, SMTP_PORT (587), SMTP_USER, SMTP_PASSWORD, SMTP_FROM, SMTP_TLS (starttls|ssl|none)
Dev: Mailpit (docker compose) — SMTP_HOST=mailpit, SMTP_PORT=1025, SMTP_TLS=none; xem thư ở http://localhost:8025
Không bao giờ ghi nội dung thư / mã vào log.
"""
import json
import os
import smtplib
import urllib.request
from email.message import EmailMessage
from email.utils import parseaddr

BREVO_URL = "https://api.brevo.com/v3/smtp/email"


def config():
    return {
        "host": os.environ.get("SMTP_HOST", ""),
        "port": int(os.environ.get("SMTP_PORT", "587")),
        "user": os.environ.get("SMTP_USER", ""),
        "password": os.environ.get("SMTP_PASSWORD", ""),
        "sender": os.environ.get("SMTP_FROM", "AirDraw <no-reply@airdraw.local>"),
        "tls": os.environ.get("SMTP_TLS", "starttls").lower(),
    }


def build(to: str, subject: str, text: str, html: str = None, sender: str = None) -> EmailMessage:
    msg = EmailMessage()
    msg["From"] = sender or config()["sender"]
    msg["To"] = to
    msg["Subject"] = subject
    msg.set_content(text)
    if html:
        msg.add_alternative(html, subtype="html")
    return msg


def send_brevo(api_key: str, to: str, subject: str, text: str, html: str = None, urlopen=None) -> bool:
    name, addr = parseaddr(config()["sender"])
    payload = {"sender": {"name": name or addr, "email": addr}, "to": [{"email": to}],
               "subject": subject, "textContent": text}
    if html:
        payload["htmlContent"] = html
    req = urllib.request.Request(BREVO_URL, data=json.dumps(payload).encode("utf-8"), method="POST",
                                 headers={"api-key": api_key, "Content-Type": "application/json",
                                          "Accept": "application/json"})
    with (urlopen or urllib.request.urlopen)(req, timeout=10) as r:
        if r.status >= 300:
            raise RuntimeError(f"Brevo trả mã {r.status}")
    return True


def send(to: str, subject: str, text: str, html: str = None, smtp_factory=None, urlopen=None) -> bool:
    api_key = os.environ.get("BREVO_API_KEY", "")
    if api_key:
        return send_brevo(api_key, to, subject, text, html, urlopen)
    c = config()
    if not c["host"]:
        raise RuntimeError("SMTP_HOST chưa được cấu hình")
    msg = build(to, subject, text, html, c["sender"])
    factory = smtp_factory or (smtplib.SMTP_SSL if c["tls"] == "ssl" else smtplib.SMTP)
    with factory(c["host"], c["port"], timeout=10) as s:
        if c["tls"] == "starttls":
            s.starttls()
        if c["user"]:
            s.login(c["user"], c["password"])
        s.send_message(msg)
    return True
