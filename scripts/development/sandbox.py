"""Start the local PostgreSQL rehearsal. Only the dedicated sandbox database is used."""
from pathlib import Path
import os
import subprocess
import sys
from dotenv import dotenv_values

root = Path(__file__).resolve().parents[2]
os.chdir(root)
settings = dotenv_values(".env", interpolate=False)
port = settings.get("POSTGRES_PORT", "55432")
env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Development",
           DATABASE_URL=f"Host=localhost;Port={port};Database=restaurantai_sandbox;Username=restaurantai;Password={settings['POSTGRES_PASSWORD']}",
           BREVO_ENABLED="false", NOTIFICATIONS__DRYRUN="true",
           NOTIFICATIONS__DEFAULTTIMEZONE="Asia/Colombo", FRONTEND_URL="http://localhost:5188",
           BACKEND_URL="http://localhost:5000", AI_SERVICE_URL="http://127.0.0.1:8000")
api = ["dotnet", "run", "--project", "backend/src/RestaurantAI.API", "--no-launch-profile", "--no-build", "--"]
subprocess.run(["docker", "compose", "up", "-d", "--wait", "postgres"], check=True)
subprocess.run(api + ["--prepare-sandbox"], env=env, check=True)
if "--create-superadmin" in sys.argv:
    import getpass
    env["ADMIN_EMAIL"] = input("Platform email: ")
    env["ADMIN_PASSWORD"] = getpass.getpass("Password (16 characters minimum): ")
    sys.exit(subprocess.call(api + ["--create-superadmin"], env=env))

children = []
try:
    children.append(subprocess.Popen(api + ["--urls", "http://localhost:5000"], env=env))
    children.append(subprocess.Popen([sys.executable, "-m", "uvicorn", "main:app", "--no-access-log"],
                                     cwd="ai-services/restaurant-ai-agents"))
    children.append(subprocess.Popen(["node", "node_modules/vite/bin/vite.js", "--strictPort"], cwd="frontend"))
    while all(child.poll() is None for child in children):
        try:
            children[0].wait(timeout=2)
        except subprocess.TimeoutExpired:
            pass
finally:
    for child in children:
        if child.poll() is None:
            if os.name == "nt":
                subprocess.run(["taskkill", "/PID", str(child.pid), "/T", "/F"], check=False)
            else:
                child.terminate()
