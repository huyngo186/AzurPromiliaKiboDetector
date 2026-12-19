import hashlib,json,pathlib,shutil,subprocess,tempfile,time,os,sys

project=pathlib.Path(__file__).resolve().parents[1]
root=project/'build'/('setup-tests-'+str(time.time_ns()));root.mkdir()
temporary=root/'Temp';temporary.mkdir();test_env=dict(os.environ,TEMP=str(temporary),TMP=str(temporary))
bundle=root/'single executable';bundle.mkdir()
setup=bundle/'AzurLua-Setup.exe'
shutil.copy2(pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else project/'release/GitHub-v0.2.18/AzurLua-0.2.18-Setup.exe',setup)
assert [p.name for p in bundle.iterdir()]==[setup.name]
source=root/'BusyClient.cs';source.write_text('class Client { static void Main() { System.Threading.Thread.Sleep(30000); } }')
fixture=root/'BusyClient.exe'
csc=pathlib.Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
subprocess.run([str(csc),'/nologo','/target:winexe','/platform:x64','/out:'+str(fixture),str(source)],check=True,capture_output=True)
def client(name):
    folder=root/name/"Client's $cash & `tick";folder.mkdir(parents=True)
    exe=folder/'GlobalClient.exe';shutil.copy2(fixture,exe);(folder/'GameAssembly.dll').write_text('fixture')
    return exe
def install(exe,target):
    before=set(temporary.glob('AzurLua-Setup-*'))
    result=subprocess.run([str(setup),'--silent','--game-exe',str(exe),'--install-root',str(target),'--no-shortcut','--no-launch'],capture_output=True,timeout=30,env=test_env)
    assert set(temporary.glob('AzurLua-Setup-*'))<=before,'Temporary extraction folder leaked'
    return result.returncode,(result.stdout+result.stderr).decode('utf8','replace')
game=client('first install');runtime=root/'runtime'
old_proxy=b'existing-input-proxy';(game.parent/'xinput1_4.dll').write_bytes(old_proxy)
code,text=install(game,runtime);assert code==0,text
settings=json.loads((runtime/'settings.json').read_text(encoding='utf8'))
assert settings['Game']==str(game) and settings['Launcher']==''
receipt=json.loads((runtime/'install-manifest.json').read_text(encoding='utf8'))
proxy_backup=next(f for f in receipt['files'] if pathlib.Path(f['path'])==game.parent/'xinput1_4.dll')
assert pathlib.Path(proxy_backup['backup']).read_bytes()==old_proxy
assert 'Library='+str(runtime/'AzurLuaHost.0.2.2.dll') in (game.parent/'azurlua-bootstrap.ini').read_text(encoding='utf16')
assert list((runtime/'mods').iterdir())==[] and settings['Enabled']=={}
assert not (runtime/'config/trial.party.ini').exists(), 'Unexpected module defaults'
print('PASS one standalone EXE installs its embedded payload, preserves the previous proxy, and handles Unicode/spaces/apostrophes/$/&/backticks')
options=runtime/'config/trial.party.ini';options.write_text('[options]\nhero_id=101003\nlevel=60\nrevision=keep\n',encoding='utf16')
old_options=options.read_bytes();(runtime/'enabled.ini').write_text('[mods]\ntrial.party=0\ncustom.mod=1\n',encoding='utf16')
custom=runtime/'mods/custom.mod/main.lua';custom.parent.mkdir();custom.write_text('keep')
bootstrap=game.parent/'azurlua-bootstrap.ini';bootstrap.write_text(bootstrap.read_text(encoding='utf16').replace('Enabled=1','Enabled=0'),encoding='utf16')
code,text=install(game,runtime);assert code==0,text
assert 'Enabled=0' in bootstrap.read_text(encoding='utf16'),'Upgrade reset the master load checkbox'
assert options.read_bytes()==old_options and custom.read_text()=='keep'
settings=json.loads((runtime/'settings.json').read_text(encoding='utf8'));assert not settings['Enabled']['trial.party'] and settings['Enabled']['custom.mod']
print('PASS standalone EXE upgrade preserves character options, enabled states and custom mods')
busy_game=client('busy');busy=subprocess.Popen([str(busy_game)],creationflags=subprocess.CREATE_NO_WINDOW)
try:
    code,text=install(busy_game,root/'busy-runtime')
    assert code!=0 and 'Exit the selected game' in text,text
    assert not (root/'busy-runtime').exists()
finally:
    busy.terminate();busy.wait(timeout=5)
print('PASS standalone EXE rejects the selected running game before writes')
bad_game=client('rollback');rollback=root/'rollback-runtime';(rollback/'Uninstall.exe').mkdir(parents=True)
sentinel=rollback/'AzurLuaHost.0.2.2.dll';sentinel.write_bytes(b'old-runtime')
code,text=install(bad_game,rollback)
assert code!=0 and 'directory blocks' in text,text
assert sentinel.read_bytes()==b'old-runtime' and not (rollback/'AzurLuaModManager.exe').exists()
assert not (bad_game.parent/'xinput1_4.dll').exists()
print('PASS standalone EXE rolls back partial-copy failure')
code,text=install(root/'missing.exe',root/'missing-runtime');assert code!=0 and not (root/'missing-runtime').exists(),text
print('PASS invalid selection fails cleanly and temporary extraction folders are removed')
print('Setup test evidence:',root)
print('Setup SHA256:',hashlib.sha256(setup.read_bytes()).hexdigest())
