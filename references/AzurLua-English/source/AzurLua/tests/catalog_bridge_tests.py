import json,pathlib,shutil,subprocess,sys,time
project=pathlib.Path(__file__).resolve().parents[1];root=project/'build'/('catalog-rpc-tests-'+str(time.time_ns()));(root/'catalog').mkdir(parents=True);shutil.copy2(project/'catalog/mods.json',root/'catalog/mods.json');bridge=project/'dist/AzurLuaLauncherBridge.exe'
def call(*args,ok=True):
 p=subprocess.run([str(bridge),str(root),*args],capture_output=True,encoding='utf-8',timeout=65);data=json.loads(p.stdout.lstrip('\ufeff'));assert (p.returncode==0)==ok and data['ok']==ok,(p.returncode,data,p.stderr);return data
listed=call('catalog','cached');assert len(listed['mods'])==len(json.loads((project/'catalog/mods.json').read_text(encoding='utf-8-sig'))['mods']) and all(not e['installed']for e in listed['mods']);call('download','../../invalid',ok=False);assert not(root/'settings.json').exists()
if'--online'in sys.argv:
 downloaded=call('download','camera.nofade');assert downloaded['id']=='camera.nofade';assert json.loads((root/'settings.json').read_text(encoding='utf-8'))['Enabled']['camera.nofade']is False
 current=next(e for e in call('catalog','cached')['mods']if e['id']=='camera.nofade');assert current['installed'];before=(root/'settings.json').read_bytes();call('download','camera.nofade',ok=False);assert (root/'settings.json').read_bytes()==before
print('PASS real catalog bridge listing, invalid-ID rejection, optional anonymous download/import, installed status and existing-choice preservation')
print('Evidence:',root)
