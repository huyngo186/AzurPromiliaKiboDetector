import hashlib,json,os,pathlib,shutil,subprocess,sys,time
project=pathlib.Path(__file__).resolve().parents[1];root=project/'build'/('native-auto-tests-'+str(time.time_ns()));root.mkdir();setup=pathlib.Path(sys.argv[1]);original=pathlib.Path(os.environ['AZURLUA_LAUNCHER_ORIGINAL_ASAR']).read_bytes()
source=root/'Fixture.cs';source.write_text('class Fixture {static void Main(){System.Threading.Thread.Sleep(30000);}}');fixture=root/'Fixture.exe';csc=pathlib.Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe';subprocess.run([str(csc),'/nologo','/target:winexe','/platform:x64','/out:'+str(fixture),str(source)],check=True,capture_output=True)
def case(name,data=original):
 base=root/name;game=base/'GameClient';game.mkdir(parents=True);exe=game/'GlobalClient.exe';shutil.copy2(fixture,exe);(game/'GameAssembly.dll').write_text('fixture');launcher=base/'1.0.2.2/launcher.exe';launcher.parent.mkdir();shutil.copy2(fixture,launcher);target=launcher.parent/'resources/app.asar';target.parent.mkdir();target.write_bytes(data);return exe,launcher,target,base/'Runtime with 空格'
def install(exe,runtime):
 p=subprocess.run([str(setup),'--silent','--game-exe',str(exe),'--install-root',str(runtime),'--no-shortcut','--no-launch'],capture_output=True,timeout=45);assert p.returncode==0,p.stdout+p.stderr;return p
def uninstall(runtime):
 p=subprocess.run([str(setup),'--silent','--uninstall','--install-root',str(runtime)],capture_output=True,timeout=40);assert p.returncode==0,p.stdout+p.stderr;return p
exe,launcher,target,runtime=case('first install');install(exe,runtime);settings=json.loads((runtime/'settings.json').read_text(encoding='utf-8'));assert settings['Launcher']==str(launcher);assert target.read_bytes()!=original;assert (runtime/'launcher/native-install.json').exists()and not(runtime/'launcher/auto-pending.json').exists();p=uninstall(runtime);assert target.read_bytes()==original;assert b'UNINSTALL_COMPLETE'in p.stdout+p.stderr
print('PASS first single-EXE install detects adjacent versioned launcher, integrates without selection, and uninstalls completely')
exe,launcher,target,runtime=case('busy launcher');busy=subprocess.Popen([str(launcher)],creationflags=subprocess.CREATE_NO_WINDOW)
try:
 install(exe,runtime);assert target.read_bytes()==original;assert (runtime/'launcher/auto-pending.json').exists();assert not(runtime/'launcher/native-install.json').exists()
finally:busy.terminate();busy.wait(timeout=5)
p=subprocess.run([str(project/'build/LauncherAutoTests.exe'),str(runtime)],capture_output=True,timeout=25);assert p.returncode==0,p.stdout+p.stderr;assert target.read_bytes()!=original and not(runtime/'launcher/auto-pending.json').exists();uninstall(runtime);assert target.read_bytes()==original
print('PASS busy launcher preserved, pending state retained, actual manager retry after exit completes automatically and restores on uninstall')
exe,launcher,target,runtime=case('unknown launcher',b'foreign resource build');install(exe,runtime);assert target.read_bytes()==b'foreign resource build';assert json.loads((runtime/'settings.json').read_text(encoding='utf-8'))['Launcher']=='';assert not(runtime/'launcher/native-install.json').exists();uninstall(runtime)
print('PASS unsupported launcher untouched; base loader installation and uninstall remain usable')
print('Evidence:',root)
