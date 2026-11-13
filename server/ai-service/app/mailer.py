"""
Gửi email qua SMTP (dùng cho mã quên mật khẩu). Cấu hình qua biến môi trường:
  SMTP_HOST, SMTP_PORT (587), SMTP_USER, SMTP_PASSWORD, SMTP_FROM, SMTP_TLS (starttls|ssl|none)
Dev: Mailpit (docker compose) — SMTP_HOST=mailpit, SMTP_PORT=1025, SMTP_TLS=none; xem thư ở http://localhost:8025
Không bao giờ ghi nội dung thư / mã vào log.
"""
import os
import smtplib
from email.message import EmailMessage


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


def send(to: str, subject: str, text: str, html: str = None, smtp_factory=None) -> bool:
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
