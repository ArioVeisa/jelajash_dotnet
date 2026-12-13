import datetime as dt
import hashlib
import hmac
import http.cookiejar
import json
import os
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
from pathlib import Path

config = dict(line.partition('=')[::2] for line in Path('.env').read_text().splitlines() if line and not line.startswith('#'))
base = os.environ.get('JELAJAH_TEST_API', 'http://127.0.0.1:'+config.get('JELAJAH_API_PORT','5090'))+'/api/v1/'
new_client = lambda: urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
client, stranger, admin = [new_client() for _ in range(3)]
def req(path, status=200, body=None, method=None, headers=None, who=client):
    if body is not None and not isinstance(body,bytes): body=json.dumps(body).encode()
    r=urllib.request.Request(base+path,body,headers={'Content-Type':'application/json',**(headers or {})},method=method)
    try:
        response=who.open(r,timeout=10); code=response.status; raw=response.read()
    except urllib.error.HTTPError as e: code=e.code; raw=e.read()
    assert code==status,(path,code,status,raw[:400])
    return json.loads(raw) if raw else None

settings=req('config'); assert settings['demo']
start=(dt.date.fromisoformat(settings['today'])+dt.timedelta(days=5)); end=start+dt.timedelta(days=2)
day=str(start); search=urllib.parse.urlencode(dict(origin='GMR',destination='YK',departureDate=day,passengers=1))
assert len(req('train-stations'))>=4
assert len(req('trains/search?'+search))==3
assert len(req('hotels/search?'+urllib.parse.urlencode(dict(city='Yogyakarta',checkIn=day,checkOut=str(end)))))==3

def register(who):
    email=f'jelajah-test-{uuid.uuid4().hex}@example.test'; password=uuid.uuid4().hex
    req('auth/register',201,dict(name='QA Jelajah',email=email,password=password),who=who); return email
email=register(client); register(stranger)
req('auth/refresh',body={},who=client); assert req('me')['email']==email
req('admin/dashboard',403)

sel=dict(scheduleId='taksaka',class_='economy',departureDate=day,passengers=1); sel['class']=sel.pop('class_')
quote=req('trains/recheck',body=sel); assert quote['total']==500000
body=dict(selection=sel,email=email,phone='081200000000',travelers=[dict(name='QA Jelajah',identityType='KTP',identityNumber='0000000000000000')],accepted=True,expectedTotal=quote['total'])
key={'Idempotency-Key':str(uuid.uuid4())}
req('bookings/train',409,{**body,'expectedTotal':1},headers=key)
b=req('bookings/train',201,body,headers=key); repeat=req('bookings/train',201,body,headers=key); assert (b['code'],b['total'])==(repeat['code'],repeat['total'])
assert b['status']=='PENDING_PAYMENT'
code=b['code']; req('bookings/'+code,404,who=stranger); req('bookings/'+code+'/documents',409)
p=req('bookings/'+code+'/payments',body={},headers=key); assert req('bookings/'+code+'/payments',body={},headers=key)['id']==p['id']
req('payments/'+p['id'],404,who=stranger)
e=dict(eventId='qa-'+uuid.uuid4().hex,paymentId=p['id'],bookingCode=code,amount=p['amount'],currency='IDR',status='SUCCEEDED')
req('webhooks/payments/sandbox',401,e,who=stranger)
def webhook(event,status):
    raw=json.dumps(event).encode(); stamp=str(int(time.time())); sig=hmac.new(config['JELAJAH_WEBHOOK_SECRET'].encode(),stamp.encode()+b'.'+raw,hashlib.sha256).hexdigest()
    return req('webhooks/payments/sandbox',status,raw,headers={'X-Jelajah-Timestamp':stamp,'X-Jelajah-Signature':sig},who=stranger)
webhook({**e,'amount':1},400); webhook(e,200); webhook(e,200)
assert req('bookings/'+code)['status']=='CONFIRMATION_PENDING'; req('bookings/'+code+'/documents',409)
req('auth/login',body=dict(email='admin@example.test',password=config['JELAJAH_ADMIN_PASSWORD']),who=admin)
req('admin/bookings/'+code+'/confirm',body={},who=admin)
assert req('bookings/'+code+'/documents')['demo']
req('bookings/'+code+'/cancel',body={'reason':'Perubahan rencana'},who=client)
refund=next(x['refund'] for x in req('admin/refunds?q='+code,who=admin) if x['code']==code)
assert any(x['id']==refund['id'] and x['section']=='refunds' for x in req('admin/dashboard',who=admin)['queue'])
req('admin/refunds/'+refund['id']+'/review',body=dict(approved=True,reason='QA sandbox'),who=admin)
settled=req('bookings/'+code); assert settled['status']=='REFUNDED' and settled['refund']['amount']==495000 and settled['paymentStatus']=='PARTIALLY_REFUNDED'; req('bookings/'+code+'/documents',409)

stay=dict(hotelId='ndalem-sela',roomId='sela-deluxe',checkIn=day,checkOut=str(end),guests=2,rooms=1)
h=req('hotels/recheck',body=stay)
hotel=req('bookings/hotel',201,{**body,'selection':stay,'expectedTotal':h['total'],'travelers':[{'name':'QA Jelajah'}]},headers={'Idempotency-Key':str(uuid.uuid4())})
assert hotel['title']=='Ndalem Sela'
room=req('admin/inventory?roomId=sela-deluxe&date='+day,who=admin)[0]
assert room['used']>=1
req('admin/inventory',409,{'roomId':'sela-deluxe','date':day,'capacity':0,'unitPrice':room['unitPrice']},method='PUT',who=admin)
req('auth/logout',204,body={}); req('me',401)
req('auth/forgot-password',202,{'email':email})
mailbox=Path('backend/src/Jelajah.Api/.mail')
for _ in range(16):
    files=[f for f in mailbox.glob('reset-*.txt') if f'Untuk: {email}\n' in f.read_text()]
    if files: break
    time.sleep(1)
assert files, 'reset email not delivered to local mailbox'
import re
reset=re.search(r'reset-password\?token=([A-F0-9]+)',files[0].read_text())[1]
new_password=uuid.uuid4().hex
req('auth/reset-password',204,{'token':reset,'password':new_password})
req('auth/reset-password',400,{'token':reset,'password':new_password})
req('auth/login',body={'email':email,'password':new_password}); assert req('me')['email']==email
assert list(mailbox.glob(f'issued-{code}.txt')), 'document email not delivered'
print('PASS: catalog, auth, ownership, price, idempotency, signed webhook, document gating, refund, hotel hold, local notification and single-use reset')
