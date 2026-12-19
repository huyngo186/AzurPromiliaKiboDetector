import json,os,pathlib,shutil,subprocess,sys,time
project=pathlib.Path(__file__).resolve().parents[1];root=project/'build'/('native-uninstall-tests-'+str(time.time_ns()));root.mkdir()
original=pathlib.Path(os.environ['AZURLUA_LAUNCHER_ORIGINAL_ASAR']).read_bytes();setup=pathlib.Path(sys.argv[1]);source=root/'Fixture.cs';source.write_text('class F {static void Main(){}}');fixture=root/'Fixture.exe'
csc=pathlib.Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe';subprocess.run([str(csc),'/nologo','/target:winexe','/platform:x64','/out:'+str(fixture),str(source)],check=True,capture_output=True)
def run(*args):return subprocess.run(list(map(str,args)),capture_output=True,timeout=40)
def case(name):
 base=root/name;game=base/'game';game.mkdir(parents=True);exe=game/'GlobalClient.exe';shutil.copy2(fixture,exe);(game/'GameAssembly.dll').write_bytes(b'official fixture');runtime=base/'runtime';p=run(setup,'--silent','--game-exe',exe,'--install-root',runtime,'--no-shortcut','--no-launch');assert p.returncode==0,p.stdout+p.stderr
 launcher=base/'official/launcher.exe';launcher.parent.mkdir();shutil.copy2(fixture,launcher);target=launcher.parent/'resources/app.asar';target.parent.mkdir();target.write_bytes(original)
 p=run(runtime/'AzurLuaLauncherSetup.exe','--install',runtime,launcher);assert p.returncode==0,p.stdout+p.stderr
 return runtime,target
runtime,target=case('restore-and-retry');p=run(setup,'--silent','--uninstall','--install-root',runtime);assert p.returncode==0,p.stdout+p.stderr;assert target.read_bytes()==original;assert not (runtime/'launcher/integration.js').exists()and not (runtime/'AzurLuaLauncherSetup.exe').exists()
p=run(setup,'--silent','--uninstall','--install-root',runtime);assert p.returncode==0,p.stdout+p.stderr;assert target.read_bytes()==original
print('PASS full installer/uninstaller restores official launcher before deleting native helpers; retries succeed with preserved user configuration')
runtime,target=case('foreign-update');target.write_bytes(b'new official update');p=run(setup,'--silent','--uninstall','--install-root',runtime);assert p.returncode!=0;assert target.read_bytes()==b'new official update';assert (runtime/'launcher/integration.js').exists()and (runtime/'AzurLuaLauncherSetup.exe').exists()
print('PASS changed launcher aborts uninstall before deleting its required native bridge and helpers')
print('Evidence:',root)
