"""Integration fixtures use a local verified original archive; never redistribute it."""
import hashlib,json,os,pathlib,shutil,struct,subprocess,time
project=pathlib.Path(__file__).resolve().parents[1]
original_path=os.environ.get('AZURLUA_LAUNCHER_ORIGINAL_ASAR')
if not original_path:raise SystemExit('Set AZURLUA_LAUNCHER_ORIGINAL_ASAR to a local original launcher archive.')
original=pathlib.Path(original_path).read_bytes()
assert hashlib.sha256(original).hexdigest()=='064b4527d62e0698003eb009ddaae0a400b07a25c350c1cc453343a31eb46cf5'
root=project/'build'/('native-launcher-tests-'+str(time.time_ns()));root.mkdir()
runtime=root/'runtime';runtime.mkdir();launcher=root/'official/launcher.exe';launcher.parent.mkdir();launcher.write_bytes(b'fixture executable; never run')
target=launcher.parent/'resources/app.asar';target.parent.mkdir();target.write_bytes(original)
(runtime/'settings.json').write_text(json.dumps({'Game':str(root/'game/AzurPromilia.exe'),'Launcher':'','Enabled':{'custom.mod':True}}),encoding='utf-8')
helper=project/'dist/AzurLuaLauncherSetup.exe'
def run(action,*args,ok=True):
 p=subprocess.run([str(helper),action,str(runtime),*map(str,args)],capture_output=True,timeout=30)
 assert (p.returncode==0)==ok,(p.returncode,p.stdout,p.stderr)
def files(data):
 h=json.loads(data[16:16+struct.unpack_from('<I',data,12)[0]]);base=8+struct.unpack_from('<I',data,4)[0];result={}
 def walk(node,prefix=''):
  for name,e in node.get('files',{}).items():
   p=prefix+name
   if 'files'in e:walk(e,p+'/')
   elif'offset'in e and not e.get('unpacked'):result[p]=(e,data[base+int(e['offset']):base+int(e['offset'])+e['size']])
 walk(h);return result
run('--install',launcher);patched=target.read_bytes();before,after=files(original),files(patched)
assert before.keys()==after.keys()
for name,(entry,data)in after.items():
 if name!='preload.js':assert before[name][1]==data,name
 else:
  assert data.startswith(before[name][1])and b'AZURLUA_NATIVE_PRELOAD'in data and str(runtime).replace('\\','\\\\').encode()in data
  assert entry['integrity']['hash']==hashlib.sha256(data).hexdigest()
  assert entry['integrity']['blocks']==[hashlib.sha256(data[i:i+entry['integrity']['blockSize']]).hexdigest()for i in range(0,len(data),entry['integrity']['blockSize'])]
receipt=json.loads((runtime/'launcher/native-install.json').read_text(encoding='utf-8'))
backup=pathlib.Path(receipt['backup']);assert backup.read_bytes()==original
assert json.loads((runtime/'settings.json').read_text(encoding='utf-8'))['Enabled']=={'custom.mod':True}
run('--install',launcher);assert target.read_bytes()==patched
assert json.loads((runtime/'launcher/native-install.json').read_text(encoding='utf-8'))['backup']==str(backup)
run('--remove');assert target.read_bytes()==original;run('--remove');assert target.read_bytes()==original
print('PASS preload-only ASAR change, all other packed bytes preserved, integrity blocks, verified original backup, repeat install/remove and preserved mod choices')
run('--install',launcher);patched=target.read_bytes();target.write_bytes(b'foreign launcher update');run('--remove',ok=False);assert target.read_bytes()==b'foreign launcher update';run('--install',launcher,ok=False);assert target.read_bytes()==b'foreign launcher update'
target.write_bytes(patched);receipt=json.loads((runtime/'launcher/native-install.json').read_text(encoding='utf-8'));backup=pathlib.Path(receipt['backup']);backup.write_bytes(b'corrupt');run('--remove',ok=False);assert target.read_bytes()==patched
backup.write_bytes(original);outside=root/'unrelated/app.asar';outside.parent.mkdir();outside.write_bytes(original);receipt['backup']=str(outside);(runtime/'launcher/native-install.json').write_text(json.dumps(receipt),encoding='utf-8');run('--remove',ok=False);assert target.read_bytes()==patched and outside.read_bytes()==original
print('PASS unknown updates, corrupted original and forged outside-backup paths are preserved; fixture archives stay under ignored build directory')
print('Evidence:',root)
