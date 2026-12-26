"""Interactive setup. No values in argv, prompts, output, or shell history."""
import getpass
import secrets
import os
from pathlib import Path
import shutil
import sys
import warnings
from urllib.parse import unquote, urlsplit

root = Path(__file__).resolve().parents[2]
try:
    from dotenv import dotenv_values, set_key
except ImportError:
    python = root / "ai-services/restaurant-ai-agents/.venv" / (
        "Scripts/python.exe" if os.name == "nt" else "bin/python")
    if not python.exists() or python.absolute() == Path(sys.executable).absolute():
        sys.exit("Install the AI worker requirements in its .venv first.")
    os.execv(str(python), [str(python), *sys.argv])

if sys.argv[1:] != ['--init'] and not sys.stdin.isatty():
    sys.exit("Run in a private terminal.")
warnings.simplefilter("error", getpass.GetPassWarning)
os.umask(0o077)


def prompt(name):
    value = getpass.getpass(name + " (blank preserves existing): ").strip()
    if any(c in value for c in "\r\n\0"):
        sys.exit("Invalid input for " + name)
    return value


def connection(value):
    if not value.startswith(("postgresql://", "postgres://")):
        return value
    try:
        uri = urlsplit(value)
        if not (uri.hostname and uri.username and uri.password and uri.path.strip("/")):
            sys.exit("Incomplete DATABASE_URL")
        values = {"Host": uri.hostname, "Port": str(uri.port or 5432),
                  "Username": unquote(uri.username), "Password": unquote(uri.password),
                  "Database": unquote(uri.path.strip("/")), "SSL Mode": "VerifyFull",
                  "Channel Binding": "Require"}
        return ";".join(k + '="' + v.replace('"', '""') + '"' for k, v in values.items())
    except ValueError:
        sys.exit("Invalid DATABASE_URL")


target = root / ".env"
if not target.exists():
    shutil.copyfile(root / ".env.example", target)
existing = dotenv_values(target, interpolate=False)
settings = {"NOTIFICATIONS__DRYRUN": "true"}
for key in ("JWT_SECRET", "AI_SERVICE_API_KEY", "POSTGRES_PASSWORD", "BREVO_WEBHOOK_SECRET"):
    if not existing.get(key):
        settings[key] = secrets.token_hex(32)

if sys.argv[1:] != ["--init"]:
    for key in ("DATABASE_URL", "JWT_SECRET", "AI_SERVICE_API_KEY", "BREVO_API_KEY",
                "BREVO_SENDER_EMAIL", "BREVO_SMS_SENDER", "BREVO_WEBHOOK_SECRET",
                "NOTIFICATIONS_ALLOWED_RECIPIENTS", "BACKEND_URL", "GEMINI_API_KEY", "GEMINI_MODEL"):
        value = prompt(key)
        if value:
            settings[key] = connection(value) if key == "DATABASE_URL" else value

for key, value in settings.items():
    set_key(target, key, value)

frontend = root / "frontend/.env"
if not frontend.exists():
    shutil.copyfile(frontend.with_name(".env.example"), frontend)
print("Saved local settings in the project .env. Dry-run enabled.")


