import os,pathlib,re,subprocess,time
project=pathlib.Path(__file__).resolve().parents[1]
root=project/'build'/('native-dom-tests-'+str(time.time_ns()));root.mkdir()
chrome=pathlib.Path(os.environ.get('AZURLUA_TEST_CHROME',r'C:\Program Files\Google\Chrome\Application\chrome.exe'))
if not chrome.exists():raise SystemExit('Set AZURLUA_TEST_CHROME to a local Chromium/Chrome executable.')
html=(project/'tests/fixtures/native-launcher.html').read_text(encoding='utf-8').replace('__INTEGRATION_SCRIPT__',(project/'launcher/integration.js').as_uri())
(root/'index.html').write_text(html,encoding='utf-8')
p=subprocess.run([str(chrome),'--headless=new','--disable-gpu','--no-first-run','--disable-background-networking','--allow-file-access-from-files','--user-data-dir='+str(root/'profile'),'--window-size=1280,770','--virtual-time-budget=1500','--dump-dom','--screenshot='+str(root/'preview.png'),(root/'index.html').as_uri()],capture_output=True,timeout=30)
s=p.stdout.decode('utf-8','replace');(root/'result.html').write_text(s,encoding='utf-8');proof=re.search(r'<pre id="proof">(.*?)</pre>',s,re.S)
assert p.returncode==0 and proof and proof.group(1).startswith('PASS'),s[-2000:]
print('PASS native DOM control bounds, no accidental launch, drawer, switches, original launch/menu handlers, React class repair, duplicate prevention, online gallery, tag search, disabled download/import and installed-state rendering')
print('Evidence:',root)
