import ctypes,hashlib,json,os,pathlib,shutil,subprocess,tempfile,time,zipfile,sys

p=pathlib.Path(__file__).resolve().parents[1]
root=p/'build'/('uninstall-tests-'+str(time.time_ns()));root.mkdir()
temporary=root/'Temp';temporary.mkdir();test_env=dict(os.environ,TEMP=str(temporary),TMP=str(temporary))
setup=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else p/'release/GitHub-v0.2.18/AzurLua-0.2.18-Setup.exe'
fixture=root/'Fixture.exe';source=root/'Fixture.cs';source.write_text('class Client { static void Main(){System.Threading.Thread.Sleep(30000);} }')
csc=pathlib.Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
subprocess.run([str(csc),'/nologo','/target:winexe','/platform:x64','/out:'+str(fixture),str(source)],check=True,capture_output=True)
def case(name):
    base=root/name;game=base/"Game's $path & `tick";game.mkdir(parents=True)
    exe=game/'GlobalClient.exe';shutil.copy2(fixture,exe);(game/'GameAssembly.dll').write_bytes(b'official-game-data')
    return game,exe,base/'runtime'
def command(args):
    result=subprocess.run(list(map(str,args)),capture_output=True,timeout=40,env=test_env)
    return result.returncode,(result.stdout+result.stderr).decode('utf8','replace')
def install(exe,runtime,installer=setup):
    code,text=command([installer,'--silent','--game-exe',exe,'--install-root',runtime,'--no-shortcut','--no-launch']);assert code==0,text
def uninstall(runtime,success=True,installer=setup):
    code,text=command([installer,'--silent','--uninstall','--install-root',runtime]);assert (code==0)==success,text
    return text
def receipt(runtime):return json.loads((runtime/'install-manifest.json').read_text(encoding='utf8'))
def report(runtime):return json.loads((runtime/'uninstall-report.json').read_text(encoding='utf8'))
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

game,exe,runtime=case('original restoration');runtime.mkdir()
proxy=game/'xinput1_4.dll';proxy.write_bytes(b'previous-input-mod')
bootstrap=game/'azurlua-bootstrap.ini';bootstrap.write_bytes(b'previous-bootstrap')
(runtime/'runtime').mkdir();(runtime/'runtime/bootstrap.lua').write_bytes(b'previous-script')
(runtime/'README.md').write_bytes(b'previous-readme');(runtime/'keep.txt').write_bytes(b'unrelated-user-file')
original_exe=sha(exe);install(exe,runtime)
assert receipt(runtime)['schema']==2 and (runtime/'Uninstall.exe').exists()
text=uninstall(runtime);assert 'UNINSTALL_COMPLETE' in text,text
assert proxy.read_bytes()==b'previous-input-mod' and bootstrap.read_bytes()==b'previous-bootstrap'
assert (runtime/'runtime/bootstrap.lua').read_bytes()==b'previous-script' and (runtime/'README.md').read_bytes()==b'previous-readme'
assert (runtime/'keep.txt').read_bytes()==b'unrelated-user-file' and sha(exe)==original_exe and (game/'GameAssembly.dll').read_bytes()==b'official-game-data'
assert not (runtime/'Uninstall.exe').exists() and not (runtime/'AzurLuaModManager.exe').exists()
assert 'UNINSTALL_COMPLETE' in uninstall(runtime)
print('PASS fresh uninstall restores verified originals, preserves unrelated/game files, removes own uninstaller, and is idempotent')

game,exe,runtime=case('upgrade lineage');(game/'xinput1_4.dll').write_bytes(b'first-original')
install(exe,runtime);install(exe,runtime);install(exe,runtime)
uninstall(runtime);assert (game/'xinput1_4.dll').read_bytes()==b'first-original'
print('PASS repeated upgrades preserve first original, never restore an older AzurLua proxy')

if (p/'release/AzurLua-0.2.5-win-x64.zip').exists():
    game,exe,runtime=case('manual installation migration');runtime.mkdir();(game/'xinput1_4.dll').write_bytes(b'preexisting-external-proxy')
    with zipfile.ZipFile(p/'release/AzurLua-0.2.5-win-x64.zip') as z:
        manifest=json.loads(z.read('AzurLua-0.2.5/release.json'))
        for entry in manifest['files']:
            if entry['scope']!='runtime':continue
            dest=runtime/entry['path'];dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(z.read('AzurLua-0.2.5/payload/'+entry['path']))
    (runtime/'settings.json').write_text(json.dumps({'Game':str(exe),'RuntimeLibrary':'AzurLuaHost.0.2.2.dll','Enabled':{'trial.party':True}}),encoding='utf8')
    install(exe,runtime);uninstall(runtime)
    assert not (runtime/'AzurLuaHost.0.2.2.dll').exists() and not (runtime/'AzurLuaModManager.exe').exists() and (runtime/'mods/trial.party/main.lua').exists()
    assert (game/'xinput1_4.dll').read_bytes()==b'preexisting-external-proxy'
    print('PASS verified manual loader is adopted and removed; existing optional mods are preserved; foreign original proxy restored')
    
else:print('SKIP legacy migration fixture: historical0.2.5 ZIP unavailable')

old=p/'release/AzurLua-0.2.5-Setup.exe'
if old.exists():
    game,exe,runtime=case('legacy lineage');(game/'xinput1_4.dll').write_bytes(b'legacy-original')
    install(exe,runtime,old);install(exe,runtime,old);install(exe,runtime)
    uninstall(runtime);assert (game/'xinput1_4.dll').read_bytes()==b'legacy-original'
    print('PASS migration of 0.2.5 update history restores earliest original backup')

game,exe,runtime=case('modified files');install(exe,runtime)
modified=runtime/'runtime/bootstrap.lua';modified.write_bytes(b'user-modified-script')
(game/'xinput1_4.dll').write_bytes(b'different-input-mod')
settings=runtime/'settings.json';settings.write_text('{"user":"custom"}',encoding='utf8')
extra=runtime/'mods/custom.mod/main.lua';extra.parent.mkdir();extra.write_bytes(b'custom-mod')
text=uninstall(runtime);assert 'UNINSTALL_PARTIAL' in text,text
assert modified.read_bytes()==b'user-modified-script' and (game/'xinput1_4.dll').read_bytes()==b'different-input-mod'
assert settings.read_text(encoding='utf8')=='{"user":"custom"}' and extra.read_bytes()==b'custom-mod'
assert (runtime/'Uninstall.exe').exists() and report(runtime)['preserved']>=3
print('PASS hash mismatches preserve modified Lua/settings/foreign proxy and keep uninstaller for retries')

game,exe,runtime=case('tampered backup');(game/'xinput1_4.dll').write_bytes(b'original')
install(exe,runtime);current=(game/'xinput1_4.dll').read_bytes()
entry=next(e for e in receipt(runtime)['ownership'] if pathlib.Path(e['path'])==game/'xinput1_4.dll')
pathlib.Path(entry['original_backup']).write_bytes(b'tampered-original')
text=uninstall(runtime);assert 'UNINSTALL_PARTIAL' in text,text
assert (game/'xinput1_4.dll').read_bytes()==current and pathlib.Path(entry['original_backup']).read_bytes()==b'tampered-original'
assert any(e['state']=='backup_hash_mismatch' for e in report(runtime)['files'])
print('PASS corrupted original backup is not restored and matching installed file is preserved')

game,exe,runtime=case('locked file');install(exe,runtime);locked=runtime/'runtime/bootstrap.lua'
kernel=ctypes.WinDLL('kernel32',use_last_error=True)
kernel.CreateFileW.argtypes=[ctypes.c_wchar_p,ctypes.c_uint32,ctypes.c_uint32,ctypes.c_void_p,ctypes.c_uint32,ctypes.c_uint32,ctypes.c_void_p];kernel.CreateFileW.restype=ctypes.c_void_p
kernel.CloseHandle.argtypes=[ctypes.c_void_p]
handle=kernel.CreateFileW(str(locked),0x80000000,1,None,3,0,None);assert handle not in (None,ctypes.c_void_p(-1).value)
try:
    text=uninstall(runtime);assert 'UNINSTALL_PARTIAL' in text and locked.exists(),text
finally:kernel.CloseHandle(handle)
assert 'UNINSTALL_COMPLETE' in uninstall(runtime) and not locked.exists() and not (runtime/'Uninstall.exe').exists()
print('PASS locked file retained; retry after unlock completes without being trapped')

for name,kind in [('forged outside path','path'),('forged payload hash','hash')]:
    game,exe,runtime=case(name);install(exe,runtime);r=receipt(runtime)
    victim=root/(name+'-victim.txt');victim.write_bytes(b'important-unrelated-file')
    if kind=='path':r['ownership'][0]['path']=str(victim);r['ownership'][0]['installed_sha256']=sha(victim)
    else:r['ownership'][0]['installed_sha256']='0'*64
    (runtime/'install-manifest.json').write_text(json.dumps(r),encoding='utf8')
    before=sha(runtime/'AzurLuaModManager.exe');uninstall(runtime,False)
    assert victim.read_bytes()==b'important-unrelated-file' and sha(runtime/'AzurLuaModManager.exe')==before and not (runtime/'uninstall-report.json').exists()
print('PASS forged receipt outside path or unrecognized hash rejected before any deletion')

game,exe,runtime=case('missing receipt repair');(game/'xinput1_4.dll').write_bytes(b'repair-original');install(exe,runtime)
(runtime/'install-manifest.json').unlink()
uninstall(runtime,False);assert (runtime/'AzurLuaModManager.exe').exists()
install(exe,runtime);uninstall(runtime);assert (game/'xinput1_4.dll').read_bytes()==b'repair-original'
print('PASS missing receipt refuses deletion; installer repairs ownership from backup and uninstall restores original')

game,exe,runtime=case('busy game');install(exe,runtime);busy=subprocess.Popen([str(exe)],creationflags=subprocess.CREATE_NO_WINDOW)
try:
    text=uninstall(runtime,False);assert 'Exit the selected game' in text and (game/'xinput1_4.dll').exists()
finally:busy.terminate();busy.wait(timeout=5)
print('PASS running game prevents uninstall before mutations')

game,exe,runtime=case('installed self uninstall');install(exe,runtime)
before=set(temporary.glob('AzurLua-Uninstall-*'))
code,text=command([runtime/'Uninstall.exe','--silent']);assert code==0,text
deadline=time.time()+12
while time.time()<deadline and not (runtime/'uninstall-report.json').exists():time.sleep(.1)
assert (runtime/'uninstall-report.json').exists() and report(runtime)['preserved']==0, text
assert not (runtime/'Uninstall.exe').exists() and not (game/'xinput1_4.dll').exists()
deadline=time.time()+8
while time.time()<deadline and not set(temporary.glob('AzurLua-Uninstall-*'))<=before:time.sleep(.1)
assert set(temporary.glob('AzurLua-Uninstall-*'))<=before,'Relocated uninstaller temporary files leaked'
print('PASS installed Uninstall.exe relocates, removes itself and game entry, and cleans its temporary copy')
print('Uninstall test evidence:',root)
