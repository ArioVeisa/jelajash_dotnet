import datetime as dt
import http.cookiejar
import json
import os
import re
import time
import urllib.error
import urllib.request
import uuid
from pathlib import Path

root = Path(__file__).resolve().parent.parent
options = dict(line.partition('=')[::2] for line in (root / '.env').read_text().splitlines() if line and not line.startswith('#'))
base = os.getenv('JELAJAH_TEST_API', 'http://127.0.0.1:' + options.get('JELAJAH_API_PORT','5090')) + '/api/v1/'
def client(): return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
me, other, admin = client(), client(), client()
def req(who, path, status=200, body=None, method=None, key=None):
    headers = {'Content-Type':'application/json'}
    if key: headers['Idempotency-Key'] = key
    request = urllib.request.Request(base + path, None if body is None else json.dumps(body).encode(), headers, method=method)
    try:
        with who.open(request,timeout=10) as r: code, data = r.status, r.read()
    except urllib.error.HTTPError as e: code, data = e.code, e.read()
    assert code == status, (path, code, status, data[:180])
    return json.loads(data) if data else None

def register(who):
    email = f'extra-{uuid.uuid4().hex}@example.test'
    req(who,'auth/register',201,{'name':'QA Demo','email':email,'password':uuid.uuid4().hex})
    return email
email = register(me)
assert req(me,'me')['emailVerified'] is False
req(me,'auth/email/send-verification',202,{})
mailbox = root / 'backend/src/Jelajah.Api/.mail'
for _ in range(15):
    found = [x for x in mailbox.glob('verify-*.txt') if f'Untuk: {email}\n' in x.read_text()]
    if found: break
    time.sleep(1)
assert found, 'verification message missing'
token = re.search(r'verify-email\?token=([A-F0-9]+)', found[0].read_text())[1]
req(me,'auth/email/verify',204,{'token':token}); req(me,'auth/email/verify',400,{'token':token})
assert req(me,'me')['emailVerified'] is True

other_email = register(other)
req(admin,'auth/login',body={'email':'admin@example.test','password':options['JELAJAH_ADMIN_PASSWORD']})
today = dt.date.fromisoformat(req(me,'config')['today']); departure = today + dt.timedelta(days=21); changed = departure+dt.timedelta(days=1)
seat_path = f'trains/taksaka/seats?departureDate={departure}&class=economy'
seat = next(x['label'] for x in req(me,seat_path) if x['available'])
selection = {'scheduleId':'taksaka','class':'economy','departureDate':str(departure),'passengers':1}
quote = req(me,'trains/recheck',body=selection)
body = {'selection':selection,'email':email,'phone':'081200001111','travelers':[{'name':'QA Demo','identityType':'KTP','identityNumber':'0000000000000000'}],'accepted':True,'expectedTotal':quote['total'],'seats':[seat]}
b = req(me,'bookings/train',201,body,key=uuid.uuid4().hex); code=b['code']
assert b['seats']==[seat]
assert next(x for x in req(me,seat_path) if x['label']==seat)['available'] is False
req(other,'bookings/train',409,{**body,'email':other_email},key=uuid.uuid4().hex)
p = req(me,f'bookings/{code}/payments',body={},key=uuid.uuid4().hex)
req(me,f'payments/{p["id"]}/simulate',body={'status':'SUCCEEDED'})
req(admin,f'admin/bookings/{code}/confirm',body={})
assert req(me,f'bookings/{code}/documents')['seats']==[seat]
req(other,f'bookings/{code}/reschedule',404,{'departureDate':str(changed)})
shifted=req(me,f'bookings/{code}/reschedule',body={'departureDate':str(changed)}); assert shifted['travelDate']==str(changed) and shifted['total']==quote['total']
assert next(x for x in req(me,seat_path) if x['label']==seat)['available'] is True

review=req(me,'hotels/ndalem-sela/reviews'); assert isinstance(review,list)
req(me,'hotels/ndalem-sela/reviews',409,{'bookingCode':code,'rating':5,'comment':'Penginapan nyaman.'})
stay={'hotelId':'ndalem-sela','roomId':'sela-deluxe','checkIn':str(departure),'checkOut':str(changed),'guests':2,'rooms':1}
price=req(me,'hotels/recheck',body=stay)['total']
hotel=req(me,'bookings/hotel',201,{**body,'selection':stay,'expectedTotal':price,'seats':[],'travelers':[{'name':'QA Demo'}]},key=uuid.uuid4().hex)
hotel_code=hotel['code']; hotel_pay=req(me,f'bookings/{hotel_code}/payments',body={},key=uuid.uuid4().hex)
req(me,f'payments/{hotel_pay["id"]}/simulate',body={'status':'SUCCEEDED'}); req(admin,f'admin/bookings/{hotel_code}/confirm',body={})
review_input={'bookingCode':hotel_code,'rating':5,'comment':'Ulasan sintetis untuk tes Jelajah.'}
req(me,'hotels/ndalem-sela/reviews',409,review_input)
if os.getenv('JELAJAH_TEST_ALLOW_LOCAL_FIXTURES')=='1':
    import subprocess
    assert re.fullmatch(r'JLJ-[A-F0-9]{16}',hotel_code)
    sql=f'''UPDATE "Bookings" SET "TravelEnd" = CURRENT_DATE - 1 WHERE "Code" = '{hotel_code}' AND "TravelerName" = 'QA Demo';'''
    result=subprocess.check_output(['docker','compose','exec','-T','postgres','psql','-U','jelajah','-d','jelajah','-v','ON_ERROR_STOP=1','-c',sql],cwd=root,text=True)
    assert 'UPDATE 1' in result
    req(other,'hotels/ndalem-sela/reviews',404,review_input)
    assert req(me,f'bookings/{hotel_code}/review-eligibility')['eligible']
    posted=req(me,'hotels/ndalem-sela/reviews',201,review_input)
    assert set(posted)=={'id','rating','comment','createdAt'}
    req(me,'hotels/ndalem-sela/reviews',409,review_input)
    assert any(x['id']==posted['id'] for x in req(other,'hotels/ndalem-sela/reviews'))
    subprocess.run(['docker','compose','exec','-T','postgres','psql','-U','jelajah','-d','jelajah','-v','ON_ERROR_STOP=1','-c',f'''DELETE FROM "HotelReviews" WHERE "BookingId" = (SELECT "Id" FROM "Bookings" WHERE "Code" = '{hotel_code}'); UPDATE "Bookings" SET "TravelEnd" = DATE '{changed}' WHERE "Code" = '{hotel_code}';'''],cwd=root,check=True,capture_output=True)
settings=req(admin,'admin/settings')
req(me,'admin/settings',403)
req(admin,'admin/settings',400,{'supportEmail':'invalid','supportMessage':'Uji'},method='PUT')
req(admin,'admin/settings',body={'supportEmail':settings['supportEmail'],'supportMessage':settings['supportMessage']},method='PUT')
assert req(me,'support')['message']==settings['supportMessage']
assert any(x['action']=='SETTINGS_UPDATED' for x in req(admin,'admin/audit-logs?q=SETTINGS_UPDATED'))
print('PASS: email verification, single-use token, seats, duplicate protection, reschedule, review eligibility and audited settings')
