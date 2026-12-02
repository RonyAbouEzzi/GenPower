"""Isolated MySQL + RabbitMQ + HTTP verification. Never touches application data."""
from pathlib import Path
from urllib.request import Request,urlopen,build_opener,HTTPCookieProcessor
from urllib.parse import quote,urlencode,urlsplit,parse_qs
from urllib.error import HTTPError
from http.cookiejar import CookieJar
from html.parser import HTMLParser
import base64,json,os,secrets,subprocess,time,uuid,hashlib,struct,atexit,socket,shutil,concurrent.futures

root=Path(__file__).resolve().parents[1];source=root
artifacts=os.environ.get('PLATFORM_TEST_ARTIFACTS_PATH')
def binary(project,directory):
 return (Path(artifacts).resolve()/'bin'/project/'debug' if artifacts else source/directory/'bin/Debug/net10.0')/(project+'.dll')
run=uuid.uuid4().hex[:8];fixture=root/'TestResults'/('platform-'+run);fixture.mkdir(parents=True);(fixture/'data').mkdir()
mysqlbin=Path(os.environ.get('PLATFORM_TEST_MYSQL_BIN',r'C:\Program Files\MySQL\MySQL Server 8.0\bin'));port=int(os.environ.get('PLATFORM_TEST_MYSQL_PORT','33416'));password=secrets.token_hex(20);broker=os.environ['PLATFORM_TEST_RABBIT_PASSWORD'];vhost='platform-test-'+run
env=dict(os.environ);env.update({'DOTNET_CLI_HOME':str(root/'TestResults/dotnet-home'),'DOTNET_GENERATE_ASPNET_CERTIFICATE':'false','MSBuildEnableWorkloadResolver':'false','DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER':'1'})
procs={};logs=[];results=[];testpassword='DieselFlow!Test2026'
def check(name,condition):
 if not condition:raise AssertionError(name)
 results.append(name);print('PASS '+name,flush=True)
def call(command,**kw):return subprocess.run(command,creationflags=subprocess.CREATE_NO_WINDOW,**kw)
def start(command,name,**kw):
 log=(fixture/(name+'.log')).open('w',encoding='utf-8');logs.append(log);p=subprocess.Popen(command,stdout=log,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW,**kw);procs[name]=p;return p
def stop(name):
 p=procs.get(name)
 if p and p.poll() is None:p.terminate();p.wait(timeout=15)
def sql(query):
 e=dict(env);e['MYSQL_PWD']=password
 p=call([str(mysqlbin/'mysql.exe'),'--no-defaults','--host=127.0.0.1',f'--port={port}','--user=root','--batch','--raw','--skip-column-names','--default-character-set=utf8mb4'],input=query,text=True,encoding='utf-8',capture_output=True,env=e)
 if p.returncode:raise RuntimeError(p.stderr)
 return p.stdout.strip()
def api(method,path,data=None):
 req=Request(os.environ.get('PLATFORM_TEST_RABBIT_MANAGEMENT_URL','http://127.0.0.1:15672').rstrip('/')+'/api'+path,method=method,data=None if data is None else json.dumps(data).encode(),headers={'Authorization':'Basic '+base64.b64encode(('genpower:'+broker).encode()).decode(),'Content-Type':'application/json'})
 with urlopen(req,timeout=10) as r:return json.loads(r.read() or b'null')
def wait(fn,seconds=45):
 until=time.monotonic()+seconds
 while time.monotonic()<until:
  try:
   value=fn()
   if value:return value
  except Exception:pass
  time.sleep(.35)
 raise AssertionError('Timed out waiting for a test service or business event')
def run_extra_checks(resume=False):
 owner=Browser(5117,'/Management').login('manager@genpower.test')
 resident=Browser(5117).login('legacy@genpower.test','Resident!Preserved2026')
 admin=Browser(5118).login('admin@dieselflow.test');manager=Browser(5118).login('manager@dieselflow.test');customer=Browser(5118).login('customer@dieselflow.test')
 owner_id=sql("SELECT Id FROM GenPowerDb.management_asp_net_users WHERE Email='manager@genpower.test';")
 generator=sql(f"SELECT Id FROM GenPowerDb.generators WHERE ManagerId='{owner_id}' AND Name='Hamra station';")
 fixed_plan=sql(f"SELECT Id FROM GenPowerDb.plans WHERE ManagerId='{owner_id}' AND BillingType='Fixed' AND Amps=5 LIMIT 1;")
 resident_id=sql("SELECT Id FROM GenPowerDb.resident_asp_net_users WHERE Email='legacy@genpower.test';")
 if not resume:
  review='/Requests/Edit?'+urlencode({'planId':fixed_plan,'generatorId':generator})
  check('Combined host retains the resident direct-submit review','Submit for approval' in resident.get(review)[1])
  resident.submit('/Requests/Edit',{'RequestedPlanId':fixed_plan,'GeneratorId':generator,'BillingType':'Fixed','Reason':'Single-host regression','intent':'submit'},form=review)
  request_id=sql(f"SELECT Id FROM GenPowerDb.resident_plan_requests WHERE CustomerId='{resident_id}' AND Status='Submitted';")
  wait(lambda:sql(f"SELECT Status FROM GenPowerDb.plan_change_requests WHERE Id='{request_id}';")=='Pending')
  check('Resident plan submission reaches management locally',bool(request_id))
  owner.submit('/Requests/Decide',{'Id':request_id,'Outcome':'Approved','GeneratorId':generator,'MeterNumber':'','InitialReading':0,'Reason':'Capacity checked'},form='/Requests')
  wait(lambda:sql(f"SELECT Status FROM GenPowerDb.subscription_copies WHERE CustomerId='{resident_id}';")=='Active')
  check('Management approval updates resident subscription locally',True)
  old_lat=sql(f"SELECT Latitude FROM GenPowerDb.customer_profiles WHERE Id='{resident_id}';")
  bad=resident.post('/Profile/Edit',{'FullName':'Legacy Updated','Phone':'+96170123456','Address':'Another location','Latitude':34,'Longitude':35.6})
  check('Active plan still locks resident service location','validation-summary-errors' in bad[1] and sql(f"SELECT Latitude FROM GenPowerDb.customer_profiles WHERE Id='{resident_id}';")==old_lat)
  sub=sql(f"SELECT Id FROM GenPowerDb.subscriptions WHERE CustomerId='{resident_id}';")
  period=time.strftime('%Y-%m');owner.submit('/Invoices/Create',{'SubscriptionId':sub,'Period':period})
  invoice=sql(f"SELECT Id FROM GenPowerDb.invoices WHERE SubscriptionId='{sub}' AND Period='{period}';")
  wait(lambda:sql(f"SELECT COUNT(*) FROM GenPowerDb.invoice_copies WHERE Id='{invoice}';")=='1')
  check('New GenPower invoice reaches resident without the broker',True)
 else:
  sub=sql(f"SELECT Id FROM GenPowerDb.subscriptions WHERE CustomerId='{resident_id}';");invoice=sql(f"SELECT Id FROM GenPowerDb.invoices WHERE SubscriptionId='{sub}' LIMIT 1;")
 code,pdf,_=resident.get('/Invoices/Download/'+invoice,True);check('Existing GenPower invoice PDF remains available',code==200 and pdf.startswith(b'%PDF'));(fixture/'genpower-invoice.pdf').write_bytes(pdf)
 run_genpower_regressions(owner,resident_id,sub,invoice,owner_id)
 # Scope and session revocation for a second warehouse.
 admin.submit('/Inventory/Warehouse',{'Name':'Tripoli warehouse','Address':'Tripoli, Lebanon','IsActive':'true','Version':0})
 second_warehouse=sql("SELECT Id FROM DieselSupplyDb.warehouses WHERE Name='Tripoli warehouse';")
 admin.submit('/Employees/Edit',{'Name':'Tripoli warehouse employee','Email':'tripoli@dieselflow.test','Role':'Warehouse','WarehouseId':second_warehouse,'Password':testpassword,'IsActive':'true'})
 scoped=Browser(5118).login('tripoli@dieselflow.test');tank=sql("SELECT Id FROM DieselSupplyDb.diesel_tanks WHERE Name='Tank A';")
 check('Warehouse employee does not see another warehouse tank','Tank A' not in scoped.get('/Inventory')[1])
 bad=scoped.post('/Inventory/Move',{'TankId':tank,'Type':'Outgoing','Quantity':1,'Reason':'Forbidden tank','Version':sql(f"SELECT Version FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")},form='/Inventory')
 check('Forged inventory POST cannot cross warehouse scope','not assigned to you' in bad[1])
 employee=sql("SELECT Id FROM DieselSupplyDb.asp_net_users WHERE Email='tripoli@dieselflow.test';")
 admin.submit('/Employees/Edit',{'Id':employee,'Name':'Tripoli warehouse employee','Email':'tripoli@dieselflow.test','Role':'Warehouse','WarehouseId':second_warehouse,'Password':'','IsActive':'false'},form='/Employees/Edit/'+employee)
 check('Deactivating employee invalidates the existing session','/Account/Login' in scoped.get('/Inventory')[2])
 check('Assigned warehouse has the preparation queue',Browser(5118).login('warehouse@dieselflow.test').get('/Deliveries/Preparation')[0]==200)
 # Competing reservations are tested with independent HTTP sessions and transactions.
 cid=sql("SELECT Id FROM DieselSupplyDb.customers WHERE Email='customer@dieselflow.test';");address=sql(f"SELECT Id FROM DieselSupplyDb.customer_addresses WHERE CustomerId='{cid}';")
 for _ in range(2):customer.submit('/Orders/Create',{'CustomerId':cid,'AddressId':address,'Quantity':3000,'RequestedDate':time.strftime('%Y-%m-%d')})
 orders=sql(f"SELECT Id FROM DieselSupplyDb.diesel_orders WHERE CustomerId='{cid}' AND RequestedLitres=3000;").splitlines()
 def approve(values):
  browser,order=values
  return browser.post('/Orders/Approve',{'id':order,'tankId':tank,'quantity':3000,'version':1},form='/Orders/Details/'+order)
 with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:list(pool.map(approve,[(admin,orders[0]),(manager,orders[1])]))
 statuses=sql(f"SELECT CONCAT(SUM(Status='Approved'),':',SUM(Status='Pending')) FROM DieselSupplyDb.diesel_orders WHERE Id IN ('{orders[0]}','{orders[1]}');")
 check('Concurrent approvals cannot oversell shared tank stock',statuses=='1:1' and sql(f"SELECT ReservedLitres FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")=='3000.000')
 bad=manager.post('/Inventory/Move',{'TankId':tank,'Type':'Measured level','Quantity':100,'Reason':'Below reservations','Version':sql(f"SELECT Version FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")},form='/Inventory/Move/'+tank)
 check('Measured level cannot invalidate existing reservations','below the reserved stock' in bad[1] and sql(f"SELECT CurrentLitres FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")=='4000.000')
 for order in orders:customer.submit('/Orders/Cancel',{'id':order,'reason':'End isolated reservation check','version':sql(f"SELECT Version FROM DieselSupplyDb.diesel_orders WHERE Id='{order}';")},form='/Orders/Details/'+order)
 check('Cancelling both test requests restores available stock',sql(f"SELECT ReservedLitres FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")=='0.000')
 # All report kinds must execute their actual query paths, including current inventory and cost estimates.
 for kind in ['Daily sales','Revenue','Profit estimate','Inventory','Stock movements','Customer purchases','Pending orders','Delivery performance','Outstanding payments']:
  check('Report query works: '+kind,manager.get('/Reports?'+urlencode({'kind':kind}))[0]==200)
 # Exercise bounded retries and dead-letter persistence for a valid envelope with unavailable business data.
 fuel=sql("SELECT Id FROM GenPowerDb.fuel_orders WHERE RequestedLitres=1000 LIMIT 1;");attempt=str(uuid.uuid4());message=str(uuid.uuid4())
 envelope={'messageId':message,'messageType':'DieselPaymentRecorded','schemaVersion':1,'occurredAtUtc':'2026-11-16T09:00:00Z','correlationId':str(uuid.uuid4()),'payload':{'orderId':fuel,'generatorOwnerId':owner_id,'invoiceId':str(uuid.uuid4()),'paymentId':attempt,'amount':1,'paymentMethod':'Simulation','timestamp':'2026-11-16T09:00:00Z','outcome':'Success'}}
 api('POST','/exchanges/'+quote(vhost,safe='')+'/genpower.events/publish',{'properties':{'delivery_mode':2},'routing_key':'genpower.payment.recorded','payload':json.dumps(envelope),'payload_encoding':'string'})
 wait(lambda:sql(f"SELECT COUNT(*) FROM DieselSupplyDb.message_logs WHERE MessageId='{message}' AND Status='DeadLettered';")=='1')
 check('Business failure retries before dead-letter handling',sql(f"SELECT COUNT(*) FROM DieselSupplyDb.message_logs WHERE MessageId='{message}' AND Status='Retry';")=='3')
 check('Failed message leaves no payment or committed inbox key',sql(f"SELECT CONCAT((SELECT COUNT(*) FROM DieselSupplyDb.payments WHERE AttemptId='{attempt}'),':',(SELECT COUNT(*) FROM DieselSupplyDb.processed_messages WHERE Id='{message}')); ")=='0:0')

def run_genpower_regressions(owner,resident_id,subscription_id,invoice_id,owner_id):
 legacy_admin=Browser(5117,'/Management').login('legacy@genpower.test')
 period=sql(f"SELECT Period FROM GenPowerDb.invoices WHERE Id='{invoice_id}';")
 area=sql(f"SELECT Id FROM GenPowerDb.areas WHERE ManagerId='{owner_id}' AND Name='Hamra, Beirut';")
 collector_email=f'collector-{run}@genpower.test'
 unassigned_email=f'unassigned-{run}@genpower.test'
 code,body,_=owner.get('/Account/CreateStaff')
 check('Manager sees a read-only copy of their business name on the team form',code==200 and
       'id="assigned-business" value="Hamra Energy" readonly' in body and 'name="BusinessName"' not in body)
 for email in (collector_email,unassigned_email):
  owner.submit('/Account/CreateStaff',{'DisplayName':'Test Collector','Email':email,'Password':testpassword,'Role':'Collector'})
 code,body,_=owner.get('/Account/Team?q=Test+Collector')
 check('Team accounts display the personal name and inherited business',code==200 and 'Test Collector' in body and 'Hamra Energy' in body)
 collector_id=sql(f"SELECT Id FROM GenPowerDb.management_asp_net_users WHERE Email='{collector_email}';")
 assignment='/Account/CollectorAreas/'+collector_id
 owner.submit(assignment,{'id':collector_id,'areaIds':area})
 collector=Browser(5117,'/Management').login(collector_email)
 unassigned=Browser(5117,'/Management').login(unassigned_email)
 sql(f"UPDATE GenPowerDb.subscriptions SET Status='Cancelled',Version=Version+1 WHERE Id='{subscription_id}';")
 code,body,_=collector.get('/Collections?period='+period)
 check('Assigned collector sees a cancelled subscription with an outstanding invoice',code==200 and 'Subscription ended' in body and invoice_id in body)
 check('Unassigned collector cannot access the historical invoice',unassigned.get('/Collections/Cash/'+invoice_id)[0]==404)
 cash='/Collections/Cash/'+invoice_id
 version=Inputs(collector.get(cash)[1]).values['version']
 collector.submit(cash,{'version':version,'cashReceived':'true'})
 wait(lambda:sql(f"SELECT Status FROM GenPowerDb.invoice_copies WHERE Id='{invoice_id}';")=='Paid')
 code,pdf,_=collector.get('/Collections/Download/'+invoice_id,True)
 check('Cash payment on a cancelled subscription reaches the resident and produces a PDF',code==200 and pdf.startswith(b'%PDF'))
 code,pdf,_=owner.get('/Reports/ExportPdf?period='+period,True)
 check('GenPower billing report exports a PDF for the chosen month',code==200 and pdf.startswith(b'%PDF'))

 pending_id=str(uuid.uuid4());invalid_id=str(uuid.uuid4())
 def profile_payload(message_id,version):
  return json.dumps({'messageId':message_id,'messageType':'CustomerProfileUpdated','schemaVersion':version,
   'occurredAtUtc':'2026-11-16T08:00:00Z','correlationId':str(uuid.uuid4()),'payload':{'customerId':resident_id,
   'fullName':'Legacy Updated','email':'legacy@genpower.test','phone':'+96170123456','address':'Beirut','version':2,
   'latitude':33.8938,'longitude':35.5018}})
 sql(f"""INSERT INTO GenPowerDb.genpower_local_outbox (Id,MessageType,RoutingKey,Payload,CreatedAt,Attempts,NextAttemptAt)
 VALUES ('{pending_id}','CustomerProfileUpdated','client.customer.updated','{profile_payload(pending_id,1)}',UTC_TIMESTAMP(6),5,UTC_TIMESTAMP(6)+INTERVAL 5 MINUTE),
 ('{invalid_id}','CustomerProfileUpdated','client.customer.updated','{profile_payload(invalid_id,2)}',UTC_TIMESTAMP(6),0,NULL);""")
 wait(lambda:sql(f"SELECT DeadLetteredAt IS NOT NULL FROM GenPowerDb.genpower_local_outbox WHERE Id='{invalid_id}';")=='1')
 check('Local worker sets aside invalid messages and respects the retry schedule',sql(f"SELECT CONCAT(Attempts,':',PublishedAt IS NULL) FROM GenPowerDb.genpower_local_outbox WHERE Id='{pending_id}';")=='5:1')
 sql(f"UPDATE GenPowerDb.genpower_local_outbox SET NextAttemptAt=UTC_TIMESTAMP(6) WHERE Id='{pending_id}';")
 wait(lambda:sql(f"SELECT Attempts FROM GenPowerDb.genpower_local_outbox WHERE Id='{pending_id}' AND PublishedAt IS NOT NULL;")=='6')
 check('Local events recover after more than four attempts',True)
 trace='/Diagnostics?messageId='+invalid_id
 code,body,_=legacy_admin.get(trace)
 check('Message activity shows local dead letters for administrator review',code==200 and 'Failed local messages' in body and invalid_id in body)
 sql(f"UPDATE GenPowerDb.genpower_local_outbox SET Payload='{profile_payload(invalid_id,1)}' WHERE Id='{invalid_id}';")
 legacy_admin.submit('/Diagnostics/Retry',{'messageId':invalid_id},form=trace)
 wait(lambda:sql(f"SELECT PublishedAt IS NOT NULL AND DeadLetteredAt IS NULL FROM GenPowerDb.genpower_local_outbox WHERE Id='{invalid_id}';")=='1')
 check('Repaired messages can be retried from Message activity',True)

def run_pagination_checks(owner,resident,admin,resident_id,other_owner):
 owner_id=sql("SELECT Id FROM GenPowerDb.management_asp_net_users WHERE Email='manager@genpower.test';")
 generator=sql(f"SELECT Id FROM GenPowerDb.generators WHERE ManagerId='{owner_id}' AND Name='Hamra station';")
 plan=sql(f"SELECT Id FROM GenPowerDb.plans WHERE ManagerId='{owner_id}' AND BillingType='Metered' LIMIT 1;")
 period='2026-10'
 trace_id=str(uuid.uuid4())
 inserts=[]
 for number in range(1,24):
  customer,subscription,meter,invoice,payment=(str(uuid.uuid4()) for _ in range(5))
  name=f'Pager resident {number:02d}'
  inserts.append(f"""
  INSERT INTO GenPowerDb.customers (Id,FullName,Email,Phone,Address,Version)
  VALUES ('{customer}','{name}','pagination{number}@genpower.test','+96170123456','Hamra',1);
  INSERT INTO GenPowerDb.subscriptions (Id,ManagerId,CustomerId,GeneratorId,PlanId,Amps,BillingType,Status,Version)
  VALUES ('{subscription}','{owner_id}','{customer}','{generator}','{plan}',5,'Metered','Active',1);
  INSERT INTO GenPowerDb.meters (Id,MeterNumber,SubscriptionId,InitialReading,LastReading,Version)
  VALUES ('{meter}','PAGER-{number:02d}','{subscription}',0,0,1);
  INSERT INTO GenPowerDb.invoices (Id,ManagerId,GeneratorId,SubscriptionId,CustomerId,CustomerName,Period,BillingType,PlanName,Amps,
    Total,PaidAmount,Currency,Status,IssuedAt,DueDate,Version)
  VALUES ('{invoice}','{owner_id}','{generator}','{subscription}','{customer}','{name}','{period}','Metered','Pagination plan',5,
    10,0,'USD','Issued','2026-10-{number:02d}','2026-11-15',1);
  INSERT INTO GenPowerDb.payment_attempts (Id,InvoiceId,CustomerId,TransactionId,Amount,Currency,Outcome,CreatedAt)
  VALUES ('{payment}','{invoice}','{resident_id}','pagination-payment-{number:02d}',10,'USD','Failed','2026-10-{number:02d}');
  INSERT INTO GenPowerDb.management_message_logs (MessageId,MessageType,Direction,Status,Detail,CreatedAt)
  VALUES ('{trace_id}','Pagination','Incoming','Processed','pagination-log-{number:02d}',UTC_TIMESTAMP(6));
  """)
 sql(''.join(inserts)+f"""
 INSERT INTO GenPowerDb.meter_readings (Id,MeterId,SubscriptionId,CustomerId,CustomerName,MeterNumber,ManagerId,Period,
   Value,PreviousValue,Status,PhotoFileName,OcrStatus,CreatedBy,CreatedAt,Version)
 VALUES ('{uuid.uuid4()}','{meter}','{subscription}','{customer}','Pager resident 23','PAGER-23','{owner_id}','{period}',
   10,0,'Confirmed','fixture.jpg','Verified','{owner_id}',UTC_TIMESTAMP(6),1);
 """)

 def follow_next(browser,path,expected,visible,absent):
  code,first,_=browser.get(path)
  link=PageLinks(first).links.get('next')
  check('Next link retains filters for '+path.split('?')[0],code==200 and link is not None and
        parse_qs(urlsplit(link).query)=={**expected,'page':['2']})
  code,second,_=browser.get(link.removeprefix(browser.prefix))
  check('Second page shows the expected records for '+path.split('?')[0],code==200 and 'Page 2 of 2' in second and visible in second and absent not in second)

 follow_next(owner,'/Subscriptions?q=Pager+resident',{'q':['Pager resident']},'PAGER-23','PAGER-01')
 query='/Readings?'+urlencode({'period':period,'status':'Missing','q':'Pager resident'})
 follow_next(owner,query,{'period':[period],'status':['Missing'],'q':['Pager resident']},'PAGER-22','PAGER-23')
 code,body,_=owner.get('/Readings?'+urlencode({'period':period,'status':'Confirmed','q':'PAGER-23','page':999}))
 check('Meter status and search find a reading outside the first page',code==200 and 'PAGER-23' in body and 'PAGER-01' not in body)
 checks='/Collections?'+urlencode({'period':period,'status':'Missing','q':'Pager resident'})
 follow_next(owner,checks,{'period':[period],'status':['Missing'],'q':['Pager resident']},'PAGER-22','PAGER-23')
 billing='/Invoices?'+urlencode({'period':period,'billingType':'Metered','q':'Pagination plan','page':999})
 code,body,_=owner.get(billing)
 check('Billing preserves its month and type and clamps out-of-range pages',code==200 and 'Page 2 of 2' in body and
       '/Invoices/Details/' in body and f'/Invoices/Details/{invoice}' not in body)
 follow_next(resident,'/Invoices/Payments?q=pagination-payment',{'q':['pagination-payment']},'pagination-payment-01','pagination-payment-23')
 code,body,_=admin.get('/Diagnostics?'+urlencode({'messageId':trace_id,'logPage':2}))
 check('Message activity can page within a traced message',code==200 and 'pagination-log-01' in body and 'pagination-log-23' not in body)

 # Use the same metered residents to exercise paid, partially paid, and other-month options.
 sql(f"""UPDATE GenPowerDb.invoices SET PaidAmount=Total,Status='Paid' WHERE Id='{invoice}';
 UPDATE GenPowerDb.invoices SET PaidAmount=5 WHERE CustomerName='Pager resident 22' AND Period='{period}';""")
 edit='/Readings/Edit?'+urlencode({'period':period})
 code,body,_=owner.get(edit)
 check('Manual reading form excludes paid meters and retains partially paid meters',code==200 and
       'role="combobox"' in body and 'PAGER-23' not in body and 'PAGER-22' in body)
 options='/Readings/ManualMeterOptions?'
 code,body,_=owner.get(options+urlencode({'period':period}))
 check('Month-specific meter options exclude a fully paid invoice',code==200 and 'PAGER-23' not in body and 'PAGER-22' in body)
 code,body,_=owner.get(options+urlencode({'period':'2026-09'}))
 check('A paid meter is available in another month with no paid invoice',code==200 and 'PAGER-23' in body)
 code,body,_=other_owner.get(options+urlencode({'period':'2026-09'}))
 check('Another manager cannot list these meter options',code==200 and 'PAGER-23' not in body and 'PAGER-22' not in body)
 code,body,_=owner.post('/Readings/Edit',{'SubscriptionId':subscription,'Period':period,'Value':11},form=edit)
 check('Manual reading submission rechecks whether the invoice is paid',code==200 and 'invoice for the selected billing month is already paid' in body)
 direct_subscription=sql("SELECT SubscriptionId FROM GenPowerDb.meters WHERE MeterNumber='PAGER-21';")
 direct_period='2026-09'
 edit='/Readings/Edit?period='+direct_period
 code,body,_=owner.get(edit)
 check('The manual form offers both save draft and confirm',code==200 and 'value="draft"' in body and 'value="confirm"' in body)
 r=owner.submit('/Readings/Edit',{'SubscriptionId':direct_subscription,'Period':direct_period,'Value':20,'intent':'confirm'},form=edit)
 reading=urlsplit(r[2]).path.rsplit('/',1)[-1]
 check('Direct confirmation records the manual reading in one submission',
       sql(f"SELECT CONCAT(Status,':',PreviousValue,':',Value) FROM GenPowerDb.meter_readings WHERE Id='{reading}';")=='Confirmed:0.000:20.000')
 wait(lambda:sql(f"SELECT Value FROM GenPowerDb.meter_reading_copies WHERE Id='{reading}';")=='20.000')
 check('Direct confirmation publishes the reading to the resident portal',True)

def check_plan_upload(owner):
 code,body,_=owner.get('/Plans/Edit')
 token=Inputs(body).values['__RequestVerificationToken']
 generator=sql("SELECT Id FROM GenPowerDb.generators WHERE Name='Hamra station';")
 check('Plan editor requires a searchable generator',code==200 and
       'id="plan-generator-search"' in body and generator in body)
 check('Plan form offers device upload and camera capture',code==200 and 'name="ImageUpload"' in body and
       'name="CameraPhoto"' in body and 'capture="environment"' in body)
 png=base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNQXVMPAAJKAVEMTrvFAAAAAElFTkSuQmCC')
 boundary='genpower-'+uuid.uuid4().hex
 fields={'__RequestVerificationToken':token,'Name':'Uploaded plan image','BillingType':'Fixed','Amps':5,
         'FixedMonthlyAmount':20,'Maintenance':0,'IsActive':'true','Version':0}
 code,body,_=owner.post('/Plans/Edit',fields)
 check('A plan cannot be saved without a generator',code==200 and 'Choose a generator for this plan.' in body)
 fields['GeneratorId']=generator
 parts=[f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'.encode() for name,value in fields.items()]
 parts.extend([f'--{boundary}\r\nContent-Disposition: form-data; name="ImageUpload"; filename="plan.png"\r\nContent-Type: image/png\r\n\r\n'.encode(),
               png,f'\r\n--{boundary}--\r\n'.encode()])
 request=Request(owner.base+owner.prefix+'/Plans/Edit',data=b''.join(parts),headers={'Content-Type':f'multipart/form-data; boundary={boundary}'})
 with owner.http.open(request,timeout=40) as response:
  html=response.read().decode()
  if 'validation-summary-errors' in html:
   (fixture/'last-http-error.html').write_text(html,encoding='utf-8')
  check('Plan image saves successfully through the multipart form',urlsplit(response.url).path=='/Management/Plans')
 image=sql("SELECT ImageUrl FROM GenPowerDb.plans WHERE Name='Uploaded plan image';")
 check('Plan stores its selected generator',
       sql("SELECT GeneratorId FROM GenPowerDb.plans WHERE Name='Uploaded plan image';")==generator)
 check('Plan stores a URL to the uploaded file',image.startswith('/plan-images/') and image.endswith('.png'))
 code,data,_=Browser(5117).get(image,True)
 check('The plan image URL serves the original upload',code==200 and data==png)
 wait(lambda:sql("SELECT CONCAT(ImageUrl,'|',GeneratorId) FROM GenPowerDb.plan_copies WHERE Name='Uploaded plan image';")
      ==f'{image}|{generator}')
 check('Resident catalogue receives the plan generator and image URL',True)

class PageLinks(HTMLParser):
 def __init__(self,html):
  super().__init__();self.links={};self.feed(html)
 def handle_starttag(self,tag,attrs):
  attributes=dict(attrs)
  if tag=='a' and attributes.get('rel') in ('prev','next'):
   self.links[attributes['rel']]=attributes.get('href')

class Inputs(HTMLParser):
 def __init__(self,html):super().__init__();self.values={};self.feed(html)
 def handle_starttag(self,tag,attrs):
  d=dict(attrs)
  if tag=='input' and d.get('name') and d.get('type')!='checkbox':self.values[d['name']]=d.get('value','')
class Browser:
 def __init__(self,port,prefix=''):self.base=f'http://127.0.0.1:{port}';self.prefix=prefix;self.http=build_opener(HTTPCookieProcessor(CookieJar()))
 def get(self,path,binary=False):
  try:
   r=self.http.open(self.base+self.prefix+path,timeout=40);body=r.read();return r.status,body if binary else body.decode(),r.url
  except HTTPError as e:return e.code,e.read().decode(),e.url
 def post(self,path,values,form=None,token=True):
  if token:
   inputs=Inputs(self.get(form or path)[1]).values;values={'__RequestVerificationToken':inputs['__RequestVerificationToken'],**values}
  try:
   r=self.http.open(Request(self.base+self.prefix+path,data=urlencode(values).encode()),timeout=40);return r.status,r.read().decode(),r.url
  except HTTPError as e:return e.code,e.read().decode(),e.url
 def submit(self,path,values,form=None):
  r=self.post(path,values,form)
  if r[0]!=200 or 'validation-summary-errors' in r[1] or ('notice error' in r[1]) or ('class="alert error"' in r[1]):
   (fixture/'last-http-error.html').write_text(r[1],encoding='utf-8');raise AssertionError(f'Form failed: {path} {r[0]} {r[2]}')
  return r
 def login(self,email,pwd=testpassword):
  r=self.submit('/Account/Login',{'Email':email,'Password':pwd});check('Sign in '+self.prefix+' '+email,'/Account/Login' not in r[2]);return self
def hash_password(pwd):
 salt=secrets.token_bytes(16);return base64.b64encode(b'\x01'+struct.pack('>III',2,100000,len(salt))+salt+hashlib.pbkdf2_hmac('sha512',pwd.encode(),salt,100000,32)).decode()
def dbstring(database):return f'Server=127.0.0.1;Port={port};Database={database};User=root;Password={password};SslMode=Preferred'
state={'fixture':str(fixture),'port':port,'password':password,'vhost':vhost,'testPassword':testpassword}
(root/'TestResults/platform-state.json').write_text(json.dumps(state,indent=2))
try:
 for candidate in [port,5117,5118]:
  with socket.socket() as probe:
   if probe.connect_ex(('127.0.0.1',candidate))==0:raise RuntimeError(f'Port {candidate} is already in use. No existing service will be modified.')
 p=call([str(mysqlbin/'mysqld.exe'),'--no-defaults','--initialize-insecure','--console',f'--basedir={mysqlbin.parent}',f'--datadir={fixture/"data"}'],capture_output=True,text=True);assert p.returncode==0,p.stderr
 start([str(mysqlbin/'mysqld.exe'),'--no-defaults','--console',f'--port={port}','--bind-address=127.0.0.1','--mysqlx=OFF','--skip-log-bin',f'--basedir={mysqlbin.parent}',f'--datadir={fixture/"data"}'],'mysql')
 wait(lambda:call([str(mysqlbin/'mysql.exe'),'--no-defaults','--host=127.0.0.1',f'--port={port}','--user=root','--execute=SELECT 1'],capture_output=True).returncode==0)
 p=call([str(mysqlbin/'mysql.exe'),'--no-defaults','--host=127.0.0.1',f'--port={port}','--user=root'],input=f"ALTER USER 'root'@'localhost' IDENTIFIED BY '{password}';",text=True,capture_output=True);assert p.returncode==0
 for app in ['admin','client']:sql((source/f'database/{app}.sql').read_text(encoding='utf-8-sig'))
 management_id=str(uuid.uuid4());resident_id=str(uuid.uuid4());manager_role=str(uuid.uuid4());resident_role=str(uuid.uuid4());admin_hash=hash_password(testpassword);resident_hash=hash_password('Resident!Preserved2026')
 for database,uid,roleid,role,hashed in [('GenPowerAdminDb',management_id,manager_role,'Admin',admin_hash),('GenPowerClientDb',resident_id,resident_role,'Customer',resident_hash)]:
  sql(f"INSERT INTO {database}.asp_net_roles(Id,Name,NormalizedName) VALUES('{roleid}','{role}','{role.upper()}'); INSERT INTO {database}.asp_net_users(Id,UserName,NormalizedUserName,Email,NormalizedEmail,EmailConfirmed,PasswordHash,SecurityStamp,ConcurrencyStamp,PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount) VALUES('{uid}','legacy@genpower.test','LEGACY@GENPOWER.TEST','legacy@genpower.test','LEGACY@GENPOWER.TEST',1,'{hashed}','{uuid.uuid4()}','{uuid.uuid4()}',0,0,1,0); INSERT INTO {database}.asp_net_user_roles VALUES('{uid}','{roleid}');")
 sql(f"INSERT INTO GenPowerClientDb.customer_profiles(Id,FullName,Phone,Address,Version,Latitude,Longitude) VALUES('{resident_id}','Legacy Resident','+96170123456','Beirut',1,33.8938,35.5018); INSERT INTO GenPowerAdminDb.customers(Id,FullName,Email,Phone,Address,Version,Latitude,Longitude) VALUES('{resident_id}','Legacy Resident','legacy@genpower.test','+96170123456','Beirut',1,33.8938,35.5018);")
 pending_id=str(uuid.uuid4());pending={'messageId':pending_id,'messageType':'CustomerProfileUpdated','schemaVersion':1,'occurredAtUtc':'2026-11-16T08:00:00Z','correlationId':str(uuid.uuid4()),'payload':{'customerId':resident_id,'fullName':'Legacy Updated','email':'legacy@genpower.test','phone':'+96170123456','address':'Beirut','version':2,'latitude':33.8938,'longitude':35.5018}}
 pending_json=json.dumps(pending).replace("'","''")
 sql(f"UPDATE GenPowerClientDb.customer_profiles SET FullName='Legacy Updated',Version=2 WHERE Id='{resident_id}'; INSERT INTO GenPowerClientDb.outbox_messages(Id,MessageType,RoutingKey,Payload,CreatedAt,PublishedAt,Attempts) VALUES('{pending_id}','CustomerProfileUpdated','client.customer.updated','{pending_json}',UTC_TIMESTAMP(6),UTC_TIMESTAMP(6),1);")
 sql((source/'database/genpower.sql').read_text(encoding='utf-8-sig'));sql((source/'database/diesel.sql').read_text(encoding='utf-8-sig'))
 toolenv=dict(env);toolenv.update({'GENPOWER_SOURCE_ADMIN':dbstring('GenPowerAdminDb'),'GENPOWER_SOURCE_CLIENT':dbstring('GenPowerClientDb'),'GENPOWER_TARGET_DB':dbstring('GenPowerDb')})
 cmd=['dotnet',str(binary('GenPower.Database','tools/GenPower.Database')),'merge-legacy',str(source)]
 p=call(cmd,env=toolenv,capture_output=True,text=True);(fixture/'migration.log').write_text(p.stdout+p.stderr);check('Legacy migration commits with all source rows',p.returncode==0)
 check('Both legacy password hashes and duplicate emails survive',sql(f"SELECT CONCAT((SELECT PasswordHash FROM GenPowerDb.management_asp_net_users WHERE Id='{management_id}')='{admin_hash}',':',(SELECT PasswordHash FROM GenPowerDb.resident_asp_net_users WHERE Id='{resident_id}')='{resident_hash}');")=='1:1')
 check('Legacy databases remain intact',sql('SELECT CONCAT((SELECT COUNT(*) FROM GenPowerAdminDb.asp_net_users),\':\',(SELECT COUNT(*) FROM GenPowerClientDb.asp_net_users));')=='1:1')
 check('Published but unprocessed legacy event is retained for replay',sql(f"SELECT PublishedAt IS NULL FROM GenPowerDb.genpower_local_outbox WHERE Id='{pending_id}';")=='1')
 p=call(cmd,env=toolenv,capture_output=True,text=True);check('Migration rerun makes no additional copies',p.returncode==0 and 'already completed' in p.stdout)
 wait(lambda:api('GET','/vhosts'));api('PUT','/vhosts/'+quote(vhost,safe=''),{});api('PUT','/permissions/'+quote(vhost,safe='')+'/genpower',{'configure':'.*','write':'.*','read':'.*'})
 testenv=dict(env);testenv.update({'GENPOWER_TEST_ADMIN_DB':dbstring('GenPowerDb'),'GENPOWER_TEST_CLIENT_DB':dbstring('GenPowerDb'),'GENPOWER_TEST_RABBIT_PASSWORD':broker,'GENPOWER_TEST_RABBIT_PORT':os.environ.get('PLATFORM_TEST_RABBIT_PORT','5672'),'GENPOWER_TEST_RABBIT_VHOST':vhost})
 # Run the two compiled test assemblies directly and require real result counters.
 # A successful launcher exit without executed tests must never count as a pass.
 import xml.etree.ElementTree as ET
 totals={}
 for assembly in ['GenPower.Tests','DieselManagement.Tests']:
  resultdir=fixture/'tests'/assembly;resultdir.mkdir(parents=True,exist_ok=True)
  dll=binary(assembly,f'tests/{assembly}')
  p=call(['dotnet','vstest',str(dll),'--Logger:trx;LogFileName=results.trx','--ResultsDirectory:'+str(resultdir)],env=testenv,capture_output=True,text=True)
  (resultdir/'console.log').write_text(p.stdout+p.stderr)
  result=resultdir/'results.trx'
  if p.returncode or not result.exists():raise AssertionError('Test assembly did not produce a successful result: '+assembly)
  counters=ET.parse(result).getroot().find('.//{*}Counters');executed=int(counters.attrib['executed']);total=int(counters.attrib['total']);failed=int(counters.attrib['failed'])
  check(assembly+' executes all tests against the isolated services',executed>0 and executed==total and failed==0)
  totals[assembly]=executed
 (fixture/'test-counts.json').write_text(json.dumps(totals,indent=2))
 appenv=dict(env);appenv.update({'ASPNETCORE_ENVIRONMENT':'Development','Stripe__SecretKey':'','Stripe__WebhookSecret':'','Ocr__Endpoint':'','Ocr__ApiKey':'','Forecast__ApiKey':'','RabbitMQ__HostName':'127.0.0.1','RabbitMQ__Port':os.environ.get('PLATFORM_TEST_RABBIT_PORT','5672'),'RabbitMQ__UserName':'genpower','RabbitMQ__Password':broker,'RabbitMQ__VirtualHost':vhost,'RabbitMQ__Enabled':'true'})
 def app(name):
  if name=='genpower':folder='GenPower';assembly='Genpower.clientapp';database='GenPowerDb';http_port=5117;extra={'Demo__Enabled':'true','Demo__Password':testpassword,'Stripe__SecretKey':'sk_test_localfixture_not_a_real_key','Stripe__PublicBaseUrl':'http://127.0.0.1:5117'}
  else:folder='DieselFlow';assembly='diesel.adminapp';database='DieselSupplyDb';http_port=5118;extra={'Bootstrap__AdminEmail':'admin@dieselflow.test','Bootstrap__AdminPassword':testpassword}
  content=fixture/'apps'/name;content.mkdir(parents=True,exist_ok=True);shutil.copy2(source/f'src/{folder}/appsettings.json',content/'appsettings.json');shutil.copytree(source/f'src/{folder}/wwwroot',content/'wwwroot',dirs_exist_ok=True)
  e=dict(appenv);e.update({'ASPNETCORE_URLS':f'http://127.0.0.1:{http_port}','ASPNETCORE_CONTENTROOT':str(content),'ConnectionStrings__DefaultConnection':dbstring(database),**extra});start(['dotnet',str(binary(assembly,f'src/{folder}'))],name,cwd=source/f'src/{folder}',env=e);wait(lambda:Browser(http_port).get('/health/live')[0]==200)
 app('genpower');app('diesel')
 wait(lambda:sql(f"SELECT FullName FROM GenPowerDb.customers WHERE Id='{resident_id}';")=='Legacy Updated');check('Retained legacy event is processed by the local dispatcher',True)
 legacy=Browser(5117,'/Management').login('legacy@genpower.test');legacy_resident=Browser(5117).login('legacy@genpower.test','Resident!Preserved2026')
 check('Resident cannot enter management by changing URL','/Management/Account/Login' in legacy_resident.get('/Management/Generators')[2])
 management_cookie_probe=Browser(5117);management_cookie_probe.http=legacy.http
 check('Management cookie cannot authenticate the resident portal','/Account/Login' in management_cookie_probe.get('/Dashboard')[2])
 check('Management static assets are served by the combined MVC app',Browser(5117).get('/management/css/site.css')[0]==200)
 owner=Browser(5117,'/Management').login('manager@genpower.test');admin=Browser(5118).login('admin@dieselflow.test')
 manager_fields={'DisplayName':'Other generator owner','Email':'otherowner@genpower.test','Password':testpassword,'Role':'Manager'}
 code,body,_=legacy.post('/Account/CreateStaff',manager_fields)
 check('Admin must provide a separate business name for a manager',code==200 and 'Enter the generator owner' in body)
 legacy.submit('/Account/CreateStaff',{**manager_fields,'BusinessName':'Other fixture business'})
 check('Admin creates a manager with separate personal and business names',
       sql("SELECT CONCAT(DisplayName,':',BusinessName) FROM GenPowerDb.management_asp_net_users WHERE Email='otherowner@genpower.test';")==
       'Other generator owner:Other fixture business')
 code,body,_=legacy.get('/Generators/Edit')
 check('Generator owner picker includes searchable business and personal names',code==200 and
       'id="generator-owner-search"' in body and 'Other fixture business' in body and 'Other generator owner' in body)
 otherowner=Browser(5117,'/Management').login('otherowner@genpower.test')
 # Persistent supplier setup through the real forms.
 admin.submit('/Inventory/Warehouse',{'Name':'Beirut warehouse','Address':'Port of Beirut','IsActive':'true','Version':0});warehouse=sql("SELECT Id FROM DieselSupplyDb.warehouses WHERE Name='Beirut warehouse';")
 admin.submit('/Inventory/Tank',{'WarehouseId':warehouse,'Name':'Tank A','CapacityLitres':10000,'MinimumLitres':500,'IsActive':'true','Version':0});tank=sql("SELECT Id FROM DieselSupplyDb.diesel_tanks WHERE Name='Tank A';")
 version=lambda table,id:sql(f"SELECT Version FROM DieselSupplyDb.{table} WHERE Id='{id}';")
 admin.submit('/Inventory/Move',{'TankId':tank,'Type':'Incoming','Quantity':5000,'UnitCost':0.8,'Reason':'Initial supplier purchase','Version':version('diesel_tanks',tank)},form='/Inventory/Move/'+tank)
 for role,email in [('Manager','manager@dieselflow.test'),('Warehouse','warehouse@dieselflow.test'),('Driver','driver@dieselflow.test'),('Driver','otherdriver@dieselflow.test')]:admin.submit('/Employees/Edit',{'Name':role+' employee','Email':email,'Role':role,'WarehouseId':warehouse if role=='Warehouse' else '', 'Password':testpassword,'IsActive':'true'})
 manager=Browser(5118).login('manager@dieselflow.test');warehouse_user=Browser(5118).login('warehouse@dieselflow.test');driver=Browser(5118).login('driver@dieselflow.test');otherdriver=Browser(5118).login('otherdriver@dieselflow.test')
 driverid=sql("SELECT Id FROM DieselSupplyDb.asp_net_users WHERE Email='driver@dieselflow.test';")
 admin.submit('/Trucks/Edit',{'PlateNumber':'BEI-101','CapacityLitres':2000,'DriverId':driverid,'IsActive':'true','Version':0});truck=sql("SELECT Id FROM DieselSupplyDb.delivery_trucks WHERE PlateNumber='BEI-101';")
 dispatch={'DispatchLocation':'Beirut depot','DispatchMapUrl':'https://www.openstreetmap.org/#map=16/33.8938/35.5018','PerKilometre':0.5}
 manager.submit('/Pricing',{'Price':1.2,'Fee':20,'UsdToLbp':89500,**dispatch});wait(lambda:sql('SELECT Price FROM GenPowerDb.fuel_prices;')=='1.2000')
 check('Supplier price reaches GenPower using RabbitMQ',True)
 owner.submit('/FuelStorage/Edit',{'Name':'Hamra owner warehouse','Address':'Hamra generator site','Latitude':33.8938,'Longitude':35.5018,'Version':0})
 owner_warehouse=sql("SELECT Id FROM GenPowerDb.fuel_warehouses WHERE Name='Hamra owner warehouse';")
 for capacity in (700,9300):
  owner.submit('/FuelStorage/EditTank',{'Form.WarehouseId':owner_warehouse,'Form.CapacityLitres':capacity,'Form.StoredLitres':0,'Form.Version':0},form='/FuelStorage/EditTank?warehouseId='+owner_warehouse)
 def place_fuel(name,phone,quantity):
  price_id=sql('SELECT PriceId FROM GenPowerDb.fuel_prices;')
  warehouse_version=sql(f"SELECT Version FROM GenPowerDb.fuel_warehouses WHERE Id='{owner_warehouse}';")
  owner.submit('/Fuel/Create',{'Name':name,'Phone':phone,'WarehouseId':owner_warehouse,'WarehouseVersion':warehouse_version,'QuotedPriceId':price_id,'Quantity':quantity,'RequestedDate':time.strftime('%Y-%m-%d')})
 check('Warehouse cannot edit prices','/Home/Denied' in warehouse_user.get('/Pricing')[2]);check('Driver cannot open inventory','/Home/Denied' in driver.get('/Inventory')[2]);check('Manager cannot administer users','/Home/Denied' in manager.get('/Employees')[2])
 denied=warehouse_user.post('/Orders/Approve',{'id':str(uuid.uuid4()),'tankId':tank,'quantity':1,'version':1},form='/Inventory');check('Forged approval POST is denied for warehouse accounts','/Home/Denied' in denied[2])
 check('Mutations require antiforgery validation',admin.post('/Pricing',{'Price':1,'Fee':0,'UsdToLbp':89500},token=False)[0]==400)
 # GenPower order while supplier offline: persistent queue and independent operation.
 stop('diesel');place_fuel('Hamra Energy','+96170123456',1000);fuel=sql("SELECT Id FROM GenPowerDb.fuel_orders ORDER BY CreatedAt DESC LIMIT 1;")
 wait(lambda:api('GET','/queues/'+quote(vhost,safe='')+'/diesel.inbox')['messages_ready']>0);check('GenPower can queue fuel orders while supplier is offline',owner.get('/Generators')[0]==200)
 app('diesel');wait(lambda:sql(f"SELECT COUNT(*) FROM DieselSupplyDb.diesel_orders WHERE ExternalOrderId='{fuel}';")=='1');order=sql(f"SELECT Id FROM DieselSupplyDb.diesel_orders WHERE ExternalOrderId='{fuel}';")
 check('External owner is linked without a second supplier login',sql("SELECT COUNT(*) FROM DieselSupplyDb.customers WHERE Source='GenPower' AND UserId IS NULL;")=='1')
 check('Another generator owner cannot open this fuel order',otherowner.get('/Fuel/Details/'+fuel)[0]==404)
 # Duplicate publishing uses the original envelope identifier.
 envelope=json.loads(sql(f"SELECT Payload FROM GenPowerDb.fuel_outbox WHERE MessageType='DieselOrderPlaced' AND JSON_UNQUOTE(JSON_EXTRACT(Payload,'$.payload.orderId'))='{fuel}';"))
 api('POST','/exchanges/'+quote(vhost,safe='')+'/genpower.events/publish',{'properties':{'delivery_mode':2,'message_id':envelope['messageId']},'routing_key':'genpower.order.placed','payload':json.dumps(envelope),'payload_encoding':'string'})
 wait(lambda:sql(f"SELECT COUNT(*) FROM DieselSupplyDb.message_logs WHERE MessageId='{envelope['messageId']}' AND Status='Duplicate';")=='1');check('Duplicate Rabbit delivery creates one business order',sql(f"SELECT COUNT(*) FROM DieselSupplyDb.diesel_orders WHERE ExternalOrderId='{fuel}';")=='1')
 manager.submit('/Orders/Approve',{'id':order,'tankId':tank,'quantity':1000,'version':version('diesel_orders',order)},form='/Orders/Details/'+order);wait(lambda:sql(f"SELECT Status FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")=='Approved')
 check('Approval reserves stock and updates GenPower',sql(f"SELECT ReservedLitres FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")=='1000.000')
 # Insufficient stock is validated before approval commits.
 place_fuel('Hamra Energy new contact','+96170999999',6000);wait(lambda:sql('SELECT COUNT(*) FROM DieselSupplyDb.diesel_orders;')=='2');too_large=sql('SELECT Id FROM DieselSupplyDb.diesel_orders WHERE RequestedLitres=6000;')
 check('External orders retain their own current contact snapshots',sql(f"SELECT ContactNumber FROM DieselSupplyDb.diesel_orders WHERE Id='{too_large}';")=='+96170999999' and sql(f"SELECT ContactNumber FROM DieselSupplyDb.diesel_orders WHERE Id='{order}';")=='+96170123456')
 bad=manager.post('/Orders/Approve',{'id':too_large,'tankId':tank,'quantity':6000,'version':1},form='/Orders/Details/'+too_large);check('Insufficient stock produces a clear error with no reservation','Insufficient available diesel' in bad[1] and sql(f"SELECT Status FROM DieselSupplyDb.diesel_orders WHERE Id='{too_large}';")=='Pending')
 from datetime import datetime,timedelta,timezone
 startdate=(datetime.now(timezone.utc)+timedelta(days=1)).strftime('%Y-%m-%dT%H:%M');enddate=(datetime.now(timezone.utc)+timedelta(days=1,hours=2)).strftime('%Y-%m-%dT%H:%M')
 manager.submit('/Deliveries/Schedule',{'OrderId':order,'TruckId':truck,'DriverId':driverid,'Quantity':1000,'Start':startdate,'End':enddate,'Version':version('diesel_orders',order)},form='/Deliveries/Schedule?orderId='+order);delivery=sql(f"SELECT Id FROM DieselSupplyDb.deliveries WHERE OrderId='{order}';")
 check('Driver cannot view another driver delivery',otherdriver.get('/Deliveries/Details/'+delivery)[0]==404)
 warehouse_user.submit('/Deliveries/Prepare',{'id':delivery,'version':version('deliveries',delivery)},form='/Deliveries/Details/'+delivery)
 check('Warehouse loading transfers physical stock to truck',sql(f"SELECT CONCAT((SELECT CurrentLitres FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}'),':',(SELECT CurrentLoadLitres FROM DieselSupplyDb.delivery_trucks WHERE Id='{truck}')); ")=='4000.000:1000.000')
 for status,qty in [('In Transit',0),('Arrived',0),('Delivered',600)]:driver.submit('/Deliveries/Progress',{'id':delivery,'status':status,'delivered':qty,'notes':'Partial delivery agreed','version':version('deliveries',delivery)},form='/Deliveries/Details/'+delivery)
 wait(lambda:sql(f"SELECT DeliveredLitres FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")=='600.000');invoice=sql(f"SELECT Id FROM DieselSupplyDb.invoices WHERE DeliveryId='{delivery}';")
 check('Partial delivery invoices actual fuel plus delivery fee once',sql(f"SELECT CONCAT(QuantityLitres,':',Total) FROM DieselSupplyDb.invoices WHERE Id='{invoice}';")=='600.000:740.00')
 check('Undelivered fuel remains tracked on truck',sql(f"SELECT CurrentLoadLitres FROM DieselSupplyDb.delivery_trucks WHERE Id='{truck}';")=='400.000')
 warehouse_user.submit('/Deliveries/Return',{'id':delivery,'reason':'Undelivered remainder returned','version':version('deliveries',delivery)},form='/Deliveries/Details/'+delivery)
 check('Physical return restores and reserves the remaining stock',sql(f"SELECT CONCAT(CurrentLitres,':',ReservedLitres) FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")=='4400.000:400.000')
 wait(lambda:sql(f"SELECT COUNT(*) FROM GenPowerDb.fuel_invoices WHERE Id='{invoice}';")=='1')
 manager.submit('/Billing/Pay',{'id':invoice,'amount':640,'method':'Cash','outcome':'Success','attempt':str(uuid.uuid4())},form='/Billing/Details/'+invoice)
 wait(lambda:sql(f"SELECT Paid FROM GenPowerDb.fuel_invoices WHERE Id='{invoice}';")=='640.00')
 check('Supplier cash payment synchronizes to the owner',True)
 owner.submit('/Fuel/Checkout',{'id':fuel,'invoiceId':invoice},form='/Fuel/Details/'+fuel)
 wait(lambda:sql(f"SELECT Outcome FROM GenPowerDb.fuel_payments WHERE InvoiceId='{invoice}';")=='Ready')
 payment=sql(f"SELECT Id FROM GenPowerDb.fuel_payments WHERE InvoiceId='{invoice}';")
 check('DieselFlow reserves the balance before GenPower opens Stripe',sql(f"SELECT CONCAT(Amount,':',Outcome,':',Method) FROM DieselSupplyDb.payments WHERE AttemptId='{payment}';")=='100.00:Pending:Stripe test card' and 'Continue to Stripe' in owner.get('/Fuel/Details/'+fuel)[1])
 blocked=manager.post('/Billing/Pay',{'id':invoice,'amount':1,'method':'Cash','outcome':'Success','attempt':str(uuid.uuid4())},form='/Billing/Details/'+invoice)
 check('The Stripe reservation blocks duplicate collection', 'Pending payments already cover' in blocked[1])
 # The C# gateway fixture verifies provider-session validation. Supply the same
 # verified result here to exercise the real RabbitMQ and supplier ledger.
 sql(f"UPDATE GenPowerDb.fuel_payments SET Outcome='Queued', RequestedOutcome='Success' WHERE Id='{payment}';")
 message=str(uuid.uuid4())
 payment_result={'messageId':message,'messageType':'DieselPaymentRecorded','schemaVersion':1,'occurredAtUtc':'2026-11-16T09:00:00Z','correlationId':str(uuid.uuid4()),'payload':{'orderId':fuel,'generatorOwnerId':sql(f"SELECT OwnerId FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';"),'invoiceId':invoice,'paymentId':payment,'amount':100,'paymentMethod':'Stripe test card','timestamp':'2026-11-16T09:00:00Z','outcome':'Success'}}
 api('POST','/exchanges/'+quote(vhost,safe='')+'/genpower.events/publish',{'properties':{'delivery_mode':2},'routing_key':'genpower.payment.recorded','payload':json.dumps(payment_result),'payload_encoding':'string'})
 wait(lambda:sql(f"SELECT Outcome FROM GenPowerDb.fuel_payments WHERE Id='{payment}';")=='Success')
 wait(lambda:sql(f"SELECT Status FROM GenPowerDb.fuel_invoices WHERE Id='{invoice}';")=='Paid')
 check('Verified Stripe payment settles the same invoice in both apps',sql(f"SELECT PaidAmount FROM DieselSupplyDb.invoices WHERE Id='{invoice}';")=='740.00')
 manager.submit('/Billing/Refund',{'id':invoice,'amount':40,'reason':'Delivery fee adjustment','attempt':str(uuid.uuid4())},form='/Billing/Details/'+invoice);wait(lambda:sql(f"SELECT Credited FROM GenPowerDb.fuel_invoices WHERE Id='{invoice}';")=='40.00')
 check('Refund is a credit and leaves immutable invoice total',sql(f"SELECT CONCAT(Total,':',CreditedAmount,':',PaidAmount) FROM DieselSupplyDb.invoices WHERE Id='{invoice}';")=='740.00:40.00:700.00')
 check('Another owner cannot download this supplier invoice',otherowner.get('/Fuel/InvoicePdf/'+invoice)[0]==404)
 # Complete the remainder and prove prices, fees, SignalR scope and cancellation rules.
 owner.submit('/Fuel/Acknowledge',{'id':fuel,'version':sql(f"SELECT Version FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")},form='/Fuel/Details/'+fuel)
 wait(lambda:sql(f"SELECT AcknowledgedLitres FROM DieselSupplyDb.diesel_orders WHERE Id='{order}';")=='600.000');check('Owner receipt acknowledgment reaches supplier',True)
 manager.submit('/Pricing',{'Price':1.5,'Fee':30,'UsdToLbp':90000,**dispatch})
 import websocket
 def connect_signalr(browser):
  code,body,_=browser.post('/hubs/updates/negotiate?negotiateVersion=1',{},token=False);assert code==200
  jar=next(h.cookiejar for h in browser.http.handlers if isinstance(h,HTTPCookieProcessor));cookie='; '.join(c.name+'='+c.value for c in jar)
  ws=websocket.create_connection('ws://127.0.0.1:5118/hubs/updates?id='+quote(json.loads(body)['connectionToken']),cookie=cookie,timeout=5)
  ws.send('{"protocol":"json","version":1}\x1e');ws.recv();return ws
 assigned_ws=connect_signalr(driver);other_ws=connect_signalr(otherdriver)
 manager.submit('/Deliveries/Schedule',{'OrderId':order,'TruckId':truck,'DriverId':driverid,'Quantity':400,'Start':startdate,'End':enddate,'Version':version('diesel_orders',order)},form='/Deliveries/Schedule?orderId='+order)
 second_delivery=sql(f"SELECT Id FROM DieselSupplyDb.deliveries WHERE OrderId='{order}' AND Id<>'{delivery}';")
 received=assigned_ws.recv();check('Assigned driver receives realtime notification','notification' in received)
 other_ws.settimeout(1)
 try:other_message=other_ws.recv();private_leak='notification' in other_message
 except websocket.WebSocketTimeoutException:private_leak=False
 assigned_ws.close();other_ws.close();check('Other driver does not receive that private notification',not private_leak)
 manager.submit('/Orders/Approve',{'id':too_large,'tankId':tank,'quantity':3000,'version':version('diesel_orders',too_large)},form='/Orders/Details/'+too_large)
 bad=manager.post('/Deliveries/Schedule',{'OrderId':too_large,'TruckId':truck,'DriverId':driverid,'Quantity':3000,'Start':startdate,'End':enddate,'Version':version('diesel_orders',too_large)},form='/Deliveries/Schedule?orderId='+too_large)
 check('Truck capacity is enforced before scheduling','enough capacity' in bad[1])
 bad=manager.post('/Deliveries/Schedule',{'OrderId':too_large,'TruckId':truck,'DriverId':driverid,'Quantity':1000,'Start':startdate,'End':enddate,'Version':version('diesel_orders',too_large)},form='/Deliveries/Schedule?orderId='+too_large)
 check('Overlapping driver and truck schedule is rejected','overlapping delivery' in bad[1])
 warehouse_user.submit('/Deliveries/Prepare',{'id':second_delivery,'version':version('deliveries',second_delivery)},form='/Deliveries/Details/'+second_delivery)
 driver.submit('/Deliveries/Progress',{'id':second_delivery,'status':'In Transit','delivered':0,'notes':'Final trip','version':version('deliveries',second_delivery)},form='/Deliveries/Details/'+second_delivery)
 wait(lambda:sql(f"SELECT Status FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")=='In Transit')
 owner.submit('/Fuel/Cancel',{'id':fuel,'reason':'Cancellation test while fuel is loaded','version':sql(f"SELECT Version FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")},form='/Fuel/Details/'+fuel)
 wait(lambda:sql(f"SELECT CancellationStatus FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")=='Declined');check('In-transit cancellation is declined without losing loaded fuel',sql(f"SELECT CurrentLoadLitres FROM DieselSupplyDb.delivery_trucks WHERE Id='{truck}';")=='400.000')
 for status,qty in [('Arrived',0),('Delivered',400)]:driver.submit('/Deliveries/Progress',{'id':second_delivery,'status':status,'delivered':qty,'notes':'Final quantity delivered','version':version('deliveries',second_delivery)},form='/Deliveries/Details/'+second_delivery)
 wait(lambda:sql(f"SELECT Status FROM GenPowerDb.fuel_orders WHERE Id='{fuel}';")=='Delivered')
 check('Remainder invoice retains original price and no second delivery fee',sql(f"SELECT CONCAT(QuantityLitres,':',PricePerLitre,':',DeliveryFee,':',Total) FROM DieselSupplyDb.invoices WHERE DeliveryId='{second_delivery}';")=='400.000:1.2000:0.00:480.00')
 check('Completed trips account for all approved fuel',sql(f"SELECT CONCAT(DeliveredLitres,':',ApprovedLitres) FROM DieselSupplyDb.diesel_orders WHERE Id='{order}';")=='1000.000:1000.000' and sql(f"SELECT CurrentLoadLitres FROM DieselSupplyDb.delivery_trucks WHERE Id='{truck}';")=='0.000')
 check('Delivered litres fill the owner warehouse tanks in order',sql(f"SELECT GROUP_CONCAT(StoredLitres ORDER BY Position SEPARATOR ':') FROM GenPowerDb.fuel_storage_tanks WHERE WarehouseId='{owner_warehouse}';")=='700.000:300.000')
 cancel_fuel=sql(f"SELECT ExternalOrderId FROM DieselSupplyDb.diesel_orders WHERE Id='{too_large}';")
 owner.submit('/Fuel/Cancel',{'id':cancel_fuel,'reason':'Cancel unused remainder','version':sql(f"SELECT Version FROM GenPowerDb.fuel_orders WHERE Id='{cancel_fuel}';")},form='/Fuel/Details/'+cancel_fuel)
 wait(lambda:sql(f"SELECT Status FROM GenPowerDb.fuel_orders WHERE Id='{cancel_fuel}';")=='Cancelled');check('Eligible cancellation releases reserved stock',sql(f"SELECT ReservedLitres FROM DieselSupplyDb.diesel_tanks WHERE Id='{tank}';")=='0.000')
 # Invalid envelopes are retained in the destination dead-letter queue.
 malformed=dict(envelope);malformed['messageId']=str(uuid.uuid4());malformed['schemaVersion']=99
 api('POST','/exchanges/'+quote(vhost,safe='')+'/genpower.events/publish',{'properties':{'delivery_mode':2},'routing_key':'genpower.order.placed','payload':json.dumps(malformed),'payload_encoding':'string'})
 wait(lambda:api('GET','/queues/'+quote(vhost,safe='')+'/diesel.dlq')['messages_ready']>0);check('Unsupported schema is dead-lettered and audited',sql(f"SELECT COUNT(*) FROM DieselSupplyDb.audit_logs WHERE EntityId='{malformed['messageId']}' AND Action='Message DeadLettered';")=='1')
 # Real invoice and report downloads, inspected separately for layout.
 status,pdf,_=manager.get('/Billing/Pdf/'+invoice,True);check('Invoice exports a PDF',status==200 and pdf.startswith(b'%PDF'));(fixture/'invoice.pdf').write_bytes(pdf)
 status,pdf,_=owner.get('/Fuel/InvoicePdf/'+invoice,True);check('GenPower downloads its owned supplier invoice PDF',status==200 and pdf.startswith(b'%PDF'));(fixture/'owner-invoice.pdf').write_bytes(pdf)
 status,xlsx,_=manager.get('/Reports?kind=Monthly+sales&format=xlsx',True);check('Filtered report exports Excel workbook',status==200 and xlsx.startswith(b'PK'));(fixture/'report.xlsx').write_bytes(xlsx)
 status,pdf,_=manager.get('/Reports?kind=Monthly+sales&format=pdf',True);check('Filtered report exports PDF',status==200 and pdf.startswith(b'%PDF'));(fixture/'report.pdf').write_bytes(pdf)
 # Direct customer flow independent from GenPower.
 customer=Browser(5118);customer.submit('/Account/Register',{'Name':'Direct Customer','Email':'customer@dieselflow.test','Phone':'+96170123456','Address':'Fanar, Lebanon','Password':testpassword,'ConfirmPassword':testpassword});cid=sql("SELECT Id FROM DieselSupplyDb.customers WHERE Email='customer@dieselflow.test';");address=sql(f"SELECT Id FROM DieselSupplyDb.customer_addresses WHERE CustomerId='{cid}';")
 customer.submit('/Orders/Create',{'CustomerId':cid,'AddressId':address,'Quantity':100,'RequestedDate':time.strftime('%Y-%m-%d')});check('Direct customer can order without GenPower',sql(f"SELECT COUNT(*) FROM DieselSupplyDb.diesel_orders WHERE CustomerId='{cid}';")=='1')
 direct_order=sql(f"SELECT Id FROM DieselSupplyDb.diesel_orders WHERE CustomerId='{cid}';")
 manager.submit('/Orders/Approve',{'id':direct_order,'tankId':tank,'quantity':100,'version':version('diesel_orders',direct_order)},form='/Orders/Details/'+direct_order)
 later_start=(datetime.now(timezone.utc)+timedelta(days=2)).strftime('%Y-%m-%dT%H:%M');later_end=(datetime.now(timezone.utc)+timedelta(days=2,hours=2)).strftime('%Y-%m-%dT%H:%M')
 manager.submit('/Deliveries/Schedule',{'OrderId':direct_order,'TruckId':truck,'DriverId':driverid,'Quantity':100,'Start':later_start,'End':later_end,'Version':version('diesel_orders',direct_order)},form='/Deliveries/Schedule?orderId='+direct_order)
 failed_delivery=sql(f"SELECT Id FROM DieselSupplyDb.deliveries WHERE OrderId='{direct_order}';")
 warehouse_user.submit('/Deliveries/Prepare',{'id':failed_delivery,'version':version('deliveries',failed_delivery)},form='/Deliveries/Details/'+failed_delivery)
 driver.submit('/Deliveries/Progress',{'id':failed_delivery,'status':'Failed','delivered':0,'notes':'Customer unavailable','version':version('deliveries',failed_delivery)},form='/Deliveries/Details/'+failed_delivery)
 check('Failed delivery creates no invoice and retains truck fuel',sql(f"SELECT COUNT(*) FROM DieselSupplyDb.invoices WHERE DeliveryId='{failed_delivery}';")=='0' and sql(f"SELECT CurrentLoadLitres FROM DieselSupplyDb.delivery_trucks WHERE Id='{truck}';")=='100.000')
 warehouse_user.submit('/Deliveries/Return',{'id':failed_delivery,'reason':'Failed trip returned','version':version('deliveries',failed_delivery)},form='/Deliveries/Details/'+failed_delivery)
 customer.submit('/Orders/Cancel',{'id':direct_order,'reason':'No longer required','version':version('diesel_orders',direct_order)},form='/Orders/Details/'+direct_order)
 check('Direct customer cancellation preserves failed delivery history',sql(f"SELECT Status FROM DieselSupplyDb.diesel_orders WHERE Id='{direct_order}';")=='Cancelled')
 check('Customer cannot open another customer order',customer.get('/Orders/Details/'+order)[0]==404);check('Customer cannot download another customer invoice',customer.get('/Billing/Pdf/'+invoice)[0]==404)
 for path in ['/Home','/Orders','/Inventory','/Deliveries','/Trucks','/Customers','/Billing','/Billing/Payments','/Pricing','/Reports','/System/Audit','/System/Messages','/Employees','/Account/Profile','/Home/Notifications']:check('Supplier page renders '+path,admin.get(path)[0]==200)
 for path in ['/Dashboard','/Generators','/Plans','/Areas','/Subscriptions','/Readings','/Invoices','/Requests','/Reports','/Account/Team','/Fuel']:check('GenPower management page renders '+path,owner.get(path)[0]==200)
 for path in ['/Dashboard','/Plans','/Requests','/Readings','/Invoices','/Profile/Edit']:check('GenPower resident page renders '+path,legacy_resident.get(path)[0]==200)
 check('Supplier forecast screen handles insufficient history honestly','Insufficient history' in manager.get('/Reports?kind=Demand+forecast')[1])
 run_extra_checks()
 run_pagination_checks(owner,legacy_resident,legacy,resident_id,otherowner)
 check_plan_upload(owner)
 # Keep this isolated run available for visual checks when explicitly requested via environment.
 state.update({'fuelOrder':fuel,'supplierOrder':order,'invoice':invoice,'tank':tank,'warehouse':warehouse,'truck':truck,'driver':driverid,'checks':len(results)});(root/'TestResults/platform-state.json').write_text(json.dumps(state,indent=2));(fixture/'results.json').write_text(json.dumps(results,indent=2));print(f'ALL {len(results)} PLATFORM CHECKS PASSED',flush=True)
 if os.environ.get('PLATFORM_TEST_HOLD')=='1':
  print('Isolated preview available at ports 5117 and 5118.',flush=True)
  while not (fixture/'stop').exists():time.sleep(1)
finally:
 (fixture/'results.json').write_text(json.dumps(results,indent=2))
 for name in list(procs):
  if name=='mysql':continue
  try:stop(name)
  except Exception:pass
 if 'mysql' in procs:
  try:
   shutdown_env={**env,'MYSQL_PWD':password}
   call([str(mysqlbin/'mysqladmin.exe'),'--no-defaults','--host=127.0.0.1',f'--port={port}',
         '--user=root','--connect-timeout=3','shutdown'],env=shutdown_env,capture_output=True,timeout=15)
  except (OSError,subprocess.TimeoutExpired):pass
  try:stop('mysql')
  except (OSError,subprocess.TimeoutExpired):pass
 for log in logs:log.close()
 try:api('DELETE','/vhosts/'+quote(vhost,safe=''))
 except Exception:pass
