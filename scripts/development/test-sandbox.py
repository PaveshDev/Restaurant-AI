"""Black-box journey against the local sandbox.py server. Uses synthetic diners."""
from concurrent.futures import ThreadPoolExecutor
from datetime import date, timedelta
from secrets import token_hex
import json
import subprocess
from uuid import uuid4
import httpx

# Avoid running synthetic registrations against a local proxy to the live database.
container = json.loads(subprocess.check_output(["docker","inspect","restaurantai-backend"]))[0]
environment = dict(item.split("=",1) for item in container["Config"]["Env"])
if not (environment.get("DATABASE_URL","").startswith("Host=postgres;Database=restaurantai_sandbox;")
        and environment.get("NOTIFICATIONS__DRYRUN") == "true"
        and container["NetworkSettings"]["Ports"]["8080/tcp"][0]["HostPort"] == "5000"):
    raise SystemExit("Start docker-compose.sandbox.yml before running the journey.")
base = "http://localhost:5000/api/"
diner = httpx.Client(base_url=base, timeout=20, headers={"X-Visit-Session": str(uuid4())})


def check(response, status=200):
    if response.status_code != status and not (status == 200 and response.status_code == 201):
        raise AssertionError(f"Expected {status}, received {response.status_code}")
    return response.json() if response.content and status == 200 else None


def register():
    suffix = token_hex(5)
    auth = check(diner.post("auth/register-restaurant", json=dict(
        restaurantName="Test Cafe " + suffix, ownerFirstName="Demo", ownerLastName="Owner",
        email=suffix+"@example.test", password=token_hex(20)+"Z!", branchName="Main",
        branchCity="Colombo", branchAddress="Test street")))
    return httpx.Client(base_url=base, timeout=20, headers={"Authorization": "Bearer "+auth["accessToken"]})


def race(client, path):
    with ThreadPoolExecutor(2) as pool:
        return sorted(pool.map(lambda _: client.post(path,json={}).status_code, range(2)))


staff = register()
other = register()
branch = check(staff.get("restaurants/current"))["branches"][0]["id"]
table = check(staff.post("tables",json=dict(restaurantBranchId=branch,label="Window",isActive=True)))
scan = "public/scan/" + table["qrToken"]
category = check(staff.post("menu/categories",json=dict(name="Lunch",sortOrder=1,isActive=True)))
dish = check(staff.post("menu/items",json=dict(name="Rice",price=25,menuCategoryId=category["id"],sortOrder=1,isAvailable=True)))
guest = dict(name="Mary Guest",phone="0771234567",email="mary@example.test",birthday="1992-02-01",
             marketingSmsOptIn=False,marketingEmailOptIn=True)
check(diner.get(scan))
check(diner.post(scan+"/signup",json=guest))
assert dish["currency"] == "LKR"
receipt = check(diner.post(scan+"/orders",headers={"Idempotency-Key":str(uuid4())},
                           json={"items":[dict(menuItemId=dish["id"],quantity=2)]}))
order = check(diner.get("public/orders/"+receipt["trackingToken"]))["id"]


def lookup():
    return check(staff.post("loyalty/lookup",json={"phone":"+94771234567"}))


mary = lookup()
customer = "loyalty/customers/"+mary["id"]
reward = "loyalty/rewards/"+mary["rewards"][0]["id"]
pay = "loyalty/orders/"+order+"/paid"
check(other.post(pay,json={}),404)
check(other.post(reward+"/redeem",json={}),404)
assert race(staff,pay)==[200,200]
assert lookup()["balance"]==50
assert race(staff,reward+"/redeem")==[200,400]
check(staff.post(reward+"/void",json={"reason":"Test"}),403)
wallet = "public/wallet/"+check(staff.post(customer+"/wallet"))["url"].split("/")[-1]
ref = "public/refer/"+check(diner.get(wallet))["referral"].split("/")[-1]
check(diner.post(ref,json=guest),400)
friend = dict(guest,name="Friend Guest",phone="0771234568",email="friend@example.test")
code = check(diner.post(ref,json=friend))["code"]
check(diner.post(ref,json=friend),400)
assert len(lookup()["rewards"])==1
friend_id = check(staff.post("loyalty/lookup",json={"code":code}))["id"]
paid = check(diner.post(scan+"/orders",headers={"Idempotency-Key":str(uuid4()),"X-Visit-Session":str(uuid4())},
                        json={"items":[dict(menuItemId=dish["id"],quantity=1)]}))
second = check(diner.get("public/orders/"+paid["trackingToken"]))["id"]
check(staff.post("loyalty/orders/"+second+"/attach",json={"customerId":friend_id}))
check(staff.post("loyalty/orders/"+second+"/paid",json={}))
assert len(lookup()["rewards"])==2
check(staff.post(customer+"/adjust",json=dict(points=10,reason="Test correction")))
entry=lookup()["ledger"][0]["id"]
check(staff.post("loyalty/ledger/"+entry+"/reverse",json=dict(reason="Undo")))
assert lookup()["balance"]==50
dates={"from":str(date.today()-timedelta(days=1)),"to":str(date.today()+timedelta(days=1))}
report=check(staff.get("insights",params=dates))["data"]
assert report["Paid revenue (LKR)"] == 75
assert report["Paid orders"]==2 and report["Qualified referrals"]==1 and report["Points issued"]==75
assert check(other.get("insights",params=dates))["data"]["Paid orders"]==0
item = check(staff.put("loyalty/catalogue",json=dict(name="Coffee",cost=40,days=7,active=True)))
check(other.post(customer+"/exchange/"+item),404)
check(staff.post(customer+"/exchange/"+item))
check(staff.post(customer+"/exchange/"+item),400)
assert lookup()["balance"]==10
assert staff.get("insights",params=dict(dates,csv=True)).headers["content-type"].startswith("text/csv")
check(other.post(customer+"/wallet"),404)
check(other.delete(customer+"/wallet"),404)
check(other.post(customer+"/adjust",json=dict(points=10,reason="Wrong tenant")),404)
check(other.post("loyalty/ledger/"+entry+"/reverse",json=dict(reason="Wrong tenant")),404)
check(other.post("loyalty/lookup",json={"phone":guest["phone"]}),404)
rights="insights/customers/"+mary["id"]
check(other.get(rights),404)
check(other.delete(rights),404)
check(staff.get(rights))
check(staff.delete(rights))
check(diner.get(wallet),404)
check(diner.get(ref),404)
check(staff.post("loyalty/lookup",json={"phone":guest["phone"]}),404)
assert check(staff.get("insights",params=dates))["data"]["Paid orders"]==2
print("PostgreSQL journey, concurrent payment and redemption, referral eligibility, reversal, analytics, isolation and anonymisation passed.")
