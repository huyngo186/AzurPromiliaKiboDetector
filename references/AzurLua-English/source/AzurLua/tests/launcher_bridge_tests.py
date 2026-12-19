import json,pathlib,subprocess,time
project=pathlib.Path(__file__).resolve().parents[1];root=project/'build'/('launcher-bridge-tests-'+str(time.time_ns()));root.mkdir();game=root/'game';game.mkdir();exe=game/'AzurPromilia.exe';exe.write_bytes(b'fixture')
settings={'Game':str(exe),'Launcher':'','Enabled':{'test.mod':True}}
(root/'settings.json').write_text(json.dumps(settings),encoding='utf-8');mod=root/'mods/test.mod';mod.mkdir(parents=True);(mod/'main.lua').write_text('return {}');(mod/'mod.ini').write_text('[mod]\napi=azlua1\nid=test.mod\nname=Test\nversion=1.0\nentry=main.lua\nenabled=true\n')
ini=game/'azurlua-bootstrap.ini';ini.write_text('[Loader]\nEnabled=1\nGame='+str(exe)+'\nLibrary='+str(root/'AzurLuaHost.dll')+'\n',encoding='utf-16');saved=(root/'settings.json').read_bytes();bridge=project/'dist/AzurLuaLauncherBridge.exe'
def call(*args,ok=True):
 p=subprocess.run([str(bridge),str(root),*args],capture_output=True,encoding='utf-8',timeout=10);assert (p.returncode==0)==ok,(p.returncode,p.stdout,p.stderr);return json.loads(p.stdout.lstrip('\ufeff'))
assert call('state')['loadEnabled'];assert not call('global','off')['loadEnabled'];assert call('global','on')['loadEnabled'];assert (root/'settings.json').read_bytes()==saved
assert not call('toggle','test.mod','off')['mods'][0]['enabled'];assert call('toggle','test.mod','on')['mods'][0]['enabled'];assert call('state')['loadEnabled']
call('global','invalid',ok=False);before=ini.read_bytes();call('toggle','unknown','on',ok=False);assert ini.read_bytes()==before
ini.write_text('[Loader]\nEnabled=1\nGame=wrong.exe\nLibrary='+str(root/'AzurLuaHost.dll')+'\n',encoding='utf-16');before=ini.read_bytes();call('global','off',ok=False);assert ini.read_bytes()==before
print('PASS bridge load flag, preserved individual choices, module switches, invalid commands and foreign bootstrap rejection')
print('Evidence:',root)
