"""Back up the local rehearsal database and compare a fresh isolated restore."""
from datetime import datetime, timezone
from pathlib import Path
import subprocess
from uuid import uuid4

root = Path(__file__).resolve().parents[2]
backup_dir = root / "backups"
backup_dir.mkdir(mode=0o700,exist_ok=True)
source = "restaurantai_sandbox"
target = "restore_check_" + uuid4().hex
stamp = datetime.now(timezone.utc)
archive = backup_dir / (source + stamp.strftime("-%Y%m%dT%H%M%S%fZ.dump"))
command = ["docker","exec","-i","restaurantai-postgres"]
query = """SELECT (SELECT COUNT(*) FROM "Orders"),
 (SELECT COALESCE(SUM("Total"),0) FROM "Orders" WHERE "PaidUtc" IS NOT NULL),
 (SELECT COALESCE(SUM("Balance"),0) FROM "LoyaltyAccount"),
 (SELECT COUNT(*) FROM customer_consents),
 (SELECT COUNT(*) FROM "RewardRedemption");"""


def totals(database):
    return subprocess.check_output(command+["psql","-U","restaurantai","-d",database,"-Atc",query])


expected = totals(source)
with archive.with_suffix(".partial").open("xb") as output:
    subprocess.run(command+["pg_dump","-U","restaurantai","-Fc",source],stdout=output,check=True)
archive.with_suffix(".partial").rename(archive)
subprocess.run(command+["createdb","-U","restaurantai",target],check=True)
try:
    with archive.open("rb") as data:
        subprocess.run(command+["pg_restore","-U","restaurantai","--exit-on-error","-d",target],stdin=data,check=True)
    if totals(target) != expected:
        raise RuntimeError("Totals differ. Pause sandbox writes and investigate.")
    elapsed = datetime.now(timezone.utc) - stamp
    print(f"Restored and verified order count, paid revenue, balances, consents and redemptions in {elapsed.total_seconds():.1f}s.")
finally:
    subprocess.run(command+["dropdb","-U","restaurantai",target],check=True)
