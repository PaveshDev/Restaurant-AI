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
dish = check(staff.post("menu/items",json=dict(name="Rice",price=900,menuCategoryId=category["id"],sortOrder=1,isAvailable=True)))
guest = dict(name="Mary Guest",phone="0771234567",email="mary@example.test",birthday="1992-02-01",
             marketingSmsOptIn=False,marketingEmailOptIn=True)
base_path = "dining/"
def post(path, body=None, status=200):
    return check(staff.post(base_path+path,json=body or {}),status)
def board():
    return check(staff.get('dining'))
def status(ticket,value):
    return check(staff.patch("orders/"+ticket+"/status",json=dict(status=value)))

rules = check(staff.get("loyalty/settings"))["rules"]
check(staff.put("loyalty/settings",json=dict(rules,signupBonus=15)))
actor = board()['actor']
seat = post('assign',dict(tableId=table['id'],waiterId=actor))
shift = post('drawer',dict(amount=500))
post('rates',dict(service=10,tax=5))
items = check(staff.get('dining/menu/'+table['id']))
assert items[0]['code'] and items[0]['price']==900
ticket = dict(requestId=str(uuid4()),items=[dict(menuItemId=dish['id'],quantity=1,notes='mild')])
order = post(seat+'/tickets',ticket)['id']
assert post(seat+'/tickets',ticket)['id']==order
# Register only after the waiter has sent the order.
claim = check(diner.post(scan+'/signup',json=guest))
assert claim['signupPoints'] == 15
claim = check(diner.post(scan+'/signup',json=guest))
assert claim['signupPoints'] == 0
second_table = check(staff.post("tables",json=dict(restaurantBranchId=branch,label="Garden",isActive=True)))
other_scan = "public/scan/" + second_table["qrToken"]
check(diner.post(other_scan+'/visit-code',json={}),400)
pair = 'ticket/'+order+'/pair'
post(pair,dict(code="wrong"),400)
preview = post(pair,dict(code=claim['pairCode']))
assert preview['name']==guest['name']
assert not board()['seats'][0]['tickets'][0]['linked']
post(pair,dict(code=claim['pairCode'],confirmation=preview['confirmation']))
assert board()['seats'][0]['tickets'][0]['linked']
assert not check(other.get("dining"))['seats']
second = check(diner.post(scan+'/orders',headers={'Idempotency-Key':str(uuid4()), 'X-Visit-Session':str(uuid4())},json=ticket))
path = 'public/orders/'+second['trackingToken']
two = check(diner.get(path))['id']
post('ticket/'+two+'/pair',dict(code=claim['pairCode']),400)
renewed = check(diner.post(scan+'/visit-code',json={}))
assert renewed['pairCode'] != claim['pairCode']
assert post('ticket/'+two+'/pair',dict(code=renewed['pairCode']))['name']==guest['name']
# Stop at preview so the second guest keeps a separate, unlinked ticket.
for key in [order,two]:
    for stage in ['Accepted','Preparing','Ready']:
        status(key,stage)
    post('ticket/'+key+'/acknowledge')
    post('ticket/'+key+'/collect')
    status(key,'Served')
check(diner.post(path+'/bill'))
assert board()['seats'][0]['requestedUtc']
post('benefits',dict(title=claim['rewardTitle'],percent=10))
select = dict(ticket=order,code=claim['rewardCode'])
quote = post(seat+'/quote',select)
assert quote['receipt']['amounts']==dict(subtotal=1800,discount=90,service=171,tax=85.5,total=1966.5)
payment = dict(selection=select,version=quote['version'],cash=1000,card=966.5,shiftId=shift)
post(seat+'/settle',dict(payment,card=1),400)
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(lambda _:staff.post('dining/'+seat+'/settle',json=payment),range(2)))
assert sorted(x.status_code for x in results)==[200,409], [x.status_code for x in results]
bill = next(x.json() for x in results if x.status_code==200)
def balance():
    return check(staff.post('loyalty/lookup',json=dict(phone=guest['phone'])))['balance']
assert balance()==825 and not board()['seats']
def register_state():
    return check(staff.get('dining/register'))
assert register_state()['shifts'][0]['expected']==1500
assert register_state()['recent'][0]['receipt']['amounts']['total']==1966.5
check(diner.post(scan+'/visit-code',json={}),400)
dates = {'from':str(date.today()-timedelta(days=1)),'to':str(date.today()+timedelta(days=1))}
assert check(staff.get('insights',params=dates))['data']['Paid revenue (LKR)']==1966.5
refund = dict(shiftId=shift,reason='Test return')
post('refund/'+bill,refund)
post('refund/'+bill,refund,409)
assert balance()==15
assert check(staff.get('insights',params=dates))['data']['Paid revenue (LKR)']==0
post('drawer',dict(shiftId=shift,amount=500))
assert register_state()['shifts'][0]['variance']==0
print('Late registration, separate guests, QR round, pickup, reward, charges, concurrent settlement, reversal and shift checks passed.')

