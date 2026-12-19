"""Prepare loader and per-mod GitHub repositories locally; never publish."""
import argparse,configparser,hashlib,json,pathlib,shutil,uuid,zipfile
p=pathlib.Path(__file__).resolve().parents[1]
a=argparse.ArgumentParser();a.add_argument('--version',default='0.2.19');a.add_argument('--mods-root',type=pathlib.Path);a.add_argument('--output-directory',type=pathlib.Path);a.add_argument('--mods-output-directory',type=pathlib.Path);args=a.parse_args()
version=args.version;out=(args.output_directory or p/'release'/('GitHub-v'+version)).resolve();modout=(args.mods_output_directory or p/'release'/'IndependentMods').resolve()
stage=p/'build'/('github-v'+version+'-'+uuid.uuid4().hex);loader=stage/'AzurLua';loader.mkdir(parents=True)
sha=lambda f:hashlib.sha256(f.read_bytes()).hexdigest()
for name in (f'AzurLua-{version}-Setup.exe',f'AzurLua-{version}-win-x64.zip'):
 if not(out/name).is_file():raise RuntimeError('Build the loader release first: '+name)
all_mod_tests={'uid_display_tests.py','uid_render_tests.py','camera_nofade_tests.py','firstperson_tests.py','wardrobe_vm_tests.py','vm_tests.py','team_vm_tests.py','loadout_vm_tests.py','cold_start_tests.py','loadout_profile_fixture.lua','vehicle_tests.py','jenga_tests.py','wardrobe_skill_tests.py'}
exclude={'build','dist','release','__pycache__','.git','.codex','logs','state','backups','config','diagnostics'}
binary={'.exe','.dll','.obj','.lib','.pdb','.pyc','.pyo','.png','.jpg','.jpeg','.log','.zip'}
for name in ['native','runtime','manager','launcher','catalog','proxy','installer','tools','tests','vendor','docs','build.ps1','native-build.cmd','README.md','DISCLAIMER.md','LICENSE','.gitignore']:
 folder=p/name
 for f in ([folder]if folder.is_file()else sorted(folder.rglob('*'))):
  if not f.is_file():continue
  rel=f.relative_to(p)
  if any(x in exclude for x in rel.parts)or f.suffix.lower()in binary:continue
  if rel.parts[0]=='tests'and f.name in all_mod_tests:continue
  if f.name in {'settings.json','enabled.ini','VALIDATION.json','damage_trace.cpp','trace-build.cmd','reload-mod.ps1'}:continue
  if rel.as_posix()=='docs/MODS.md':continue
  if f.is_symlink():raise RuntimeError('Linked source '+str(f))
  dest=loader/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,dest)
assert not(loader/'mods').exists()
shutil.copy2(p/'docs/MODS.md',loader/'docs/MODS.md')

def archive(folder,destination):
 if destination.exists():raise RuntimeError('Refusing to overwrite '+str(destination))
 with zipfile.ZipFile(destination,'w',zipfile.ZIP_DEFLATED,compresslevel=9)as z:
  for f in sorted(folder.rglob('*')):
   if f.is_file()and not any(x in exclude for x in f.relative_to(folder).parts):z.write(f,folder.name+'/'+f.relative_to(folder).as_posix())
 return destination

specs={
 'trial.party':('AzurLua-TrialParty',['team_vm_tests.py','loadout_vm_tests.py','vm_tests.py','loadout_profile_fixture.lua'],'试用编队','三个位置分别选择不同角色、1～100 级、0～12 临阶、0～6 定弦及五槽装备。支持继承、不装备或本地配置。空位自动跳过并保留设置。默认 **F8** 应用／还原，可自定义快捷键。保存配置不自动应用；重启不重放命令。使用已有队员的战斗实例身份，不改变账号拥有状态。服务端最终伤害缩放仍需单独验证。'),
 'camera.firstperson':('AzurLua-FirstPerson',['firstperson_tests.py'],'第一人称','默认 **F7** 切换第一／第三人称，可自定义快捷键。隐藏头部、头发及关联头饰，保留身体和原角色骨骼、碰撞。支持视野、眼位高度、水平前移和稳定机位。机位以实际头颈定位，绘制前校正移动跟随。菜单、拍照和演出相机期间暂停，停用或还原后恢复相机和模型。已修正脖子偏心、前进跟随和低头看到模型内部，用户实测反馈正常。'),
 'camera.nofade':('AzurLua-NoFade',['camera_nofade_tests.py'],'角色反虚化','启用后关闭自机俯视和近距离虚化，保留原有碰撞和其他角色行为；停用恢复原参数。'),
 'wardrobe.local':('AzurLua-Wardrobe',['wardrobe_vm_tests.py','wardrobe_skill_tests.py'],'本地皮肤装扮','在管理器选择当前队伍中的角色及已存在本地的皮肤，点击应用。已实测涂山小玉“桃兔绮乐”和阿比“羽梦颂歌”的外观、技能及伤害。不下载游戏资源、不购买皮肤、不改变账号拥有状态。停止或点击全部还原可恢复。'),
 'vehicle.local':('AzurLua-Vehicles',['vehicle_tests.py'],'载具本地试用','需要 AzurLua0.2.18+ 管理器。在模组配置中选择本地载具并骑乘；T 下车，停用恢复角色。'),
 'puzzle.jenga':('AzurLua-Jenga',['jenga_tests.py'],'搭建必定成功','进入搭建小游戏后直接点击鼠标，不使用 F9，不自动点击；退出或停用后还原。'),
 'uid.display':('AzurLua-UID',['uid_display_tests.py','uid_render_tests.py'],'UID 与玩家名称','支持保留、隐藏、自定义显示 UID，以及自定义本地玩家名称。覆盖大世界、个人信息和拍照预览／保存；绘制前处理避免首次闪现。自定义 UID 保留前导零，不改变真实账号标识。停用恢复原显示。')}
module_meta=[];mods=args.mods_root or p/'mods'
if mods.exists():
 for mid,(repo,tests,title,usage)in specs.items():
  folder=mods/mid
  if not folder.is_dir():continue
  ini=configparser.ConfigParser(interpolation=None);ini.read(folder/'mod.ini',encoding='utf-8-sig');ver=ini['mod']['version'];assert ini['mod']['id']==mid
  target=stage/repo;(target/'mod').mkdir(parents=True);assets=modout/(repo+'-v'+ver);assets.mkdir(parents=True,exist_ok=True)
  for f in sorted(folder.rglob('*')):
   if not f.is_file():continue
   if f.suffix.lower()not in {'.lua','.ini','.md'}and f.name!='LICENSE'and f.relative_to(folder).as_posix()!='config.ui.json':raise RuntimeError('Unexpected module payload '+str(f))
   dest=target/'mod'/f.relative_to(folder);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,dest)
  shutil.copy2(p/'LICENSE',target/'LICENSE');shutil.copy2(p/'LICENSE',target/'mod/LICENSE');shutil.copy2(p/'.gitignore',target/'.gitignore')
  (target/'tests').mkdir();(target/'tools').mkdir()
  for name in tests:
   s=(p/'tests'/name).read_text(encoding='utf-8-sig')
   if name.endswith('.py'):
    first=s.index('\n')+1;s=s[:first]+'import os,pathlib\nloader=pathlib.Path(os.environ["AZURLUA_LOADER_ROOT"]).resolve()\n'+s[first:]
    for base in ('p','project','base'):
     for tail in ("/'runtime/bootstrap.lua'","/'runtime'/'bootstrap.lua'","/'build/VMFixture.exe'","/'build'/'VMFixture.exe'"):s=s.replace(base+tail,'loader'+tail)
    s=s.replace('mods/'+mid,'mod')
   (target/'tests'/name).write_text(s,encoding='utf8')
  (target/'test.ps1').write_text('''param([Parameter(Mandatory=$true)][string]$LoaderRoot)
$ErrorActionPreference='Stop'
$env:AZURLUA_LOADER_ROOT=[IO.Path]::GetFullPath($LoaderRoot)
if(-not (Test-Path -LiteralPath (Join-Path $env:AZURLUA_LOADER_ROOT 'build\\VMFixture.exe'))){throw 'Build the separate AzurLua loader source first.'}
Set-Location -LiteralPath $PSScriptRoot
foreach($test in @(Get-ChildItem -LiteralPath tests -File -Filter '*.py' | Sort-Object Name)){
 python $test.FullName
 if($LASTEXITCODE -ne 0){throw ('Module test failed: '+$test.Name)}
}
''',encoding='utf-8-sig')
  (target/'tools/package.py').write_text('''import argparse,configparser,pathlib,zipfile,hashlib
p=pathlib.Path(__file__).resolve().parents[1];a=argparse.ArgumentParser();a.add_argument('--output',type=pathlib.Path,required=True);out=a.parse_args().output;out.mkdir(parents=True,exist_ok=True);folder=p/'mod'
c=configparser.ConfigParser(interpolation=None);c.read(folder/'mod.ini',encoding='utf-8-sig');mid=c['mod']['id'];name=mid+'-'+c['mod']['version']+'.zip';dest=out/name
if dest.exists():raise RuntimeError('Refusing to overwrite '+name)
with zipfile.ZipFile(dest,'w',zipfile.ZIP_DEFLATED,compresslevel=9)as z:
 for f in sorted(folder.rglob('*')):
  if f.is_file():
   if f.suffix.lower()not in {'.lua','.ini','.md'}and f.name!='LICENSE'and f.relative_to(folder).as_posix()!='config.ui.json':raise RuntimeError('Unexpected payload '+str(f))
   z.write(f,mid+'/'+f.relative_to(folder).as_posix())
(out/'SHA256SUMS.txt').write_text(hashlib.sha256(dest.read_bytes()).hexdigest()+'  '+name+'\\n',encoding='ascii')
''',encoding='utf8')
  (target/'README.md').write_text('# '+repo+'\n\n**'+title+'** · '+mid+' **'+ver+'**\n\nAuthor: **horizon8964** · [MIT](LICENSE) · Windows x64\n\nThis repository contains only this optional mod. The loader and EXE manager are maintained separately in **AzurLua**.\n\n## 安装 / Install\n\n1. 先安装独立仓库 AzurLua 的 EXE 加载器（推荐 0.2.19，运行时脚本需 0.2.12+）。\n2. 从本仓库 Releases 下载 `'+mid+'-'+ver+'.zip`。\n3. 在管理器点击 **导入 Lua 模组**，选择 ZIP 后勾选启用；导入默认关闭。\n4. 正常启动游戏进入大世界，在管理器打开此模组配置。\n\n## 使用\n\n'+usage+'\n\n## Tests and packaging\n\nBuild the separate AzurLua source, then run:\n\n```powershell\npowershell -ExecutionPolicy Bypass -File .\\test.ps1 -LoaderRoot ..\\AzurLua\npython tools/package.py --output release\n```\n\nThe test fixture/runtime are supplied by the loader tree; module source is only under `mod/`. Packaging creates one ZIP that the manager can import and refuses to overwrite an existing archive.\n\n## Compatibility\n\nCurrently tested on the Chinese client. Other clients and game versions require runtime/API validation. No game models, textures, executables, personal configuration or runtime logs are included.\n',encoding='utf8')
  (target/'RELEASE-NOTES.md').write_text('# '+repo+' '+ver+'\n\n'+usage+'\n\nDownload `'+mid+'-'+ver+'.zip`, then import it in AzurLua Mod Manager. This release contains only this mod. Author: horizon8964; MIT.\n',encoding='utf8')
  # ZIP root uses the module ID even though its repository stores source under mod/.
  zpath=assets/(mid+'-'+ver+'.zip')
  if zpath.exists():raise RuntimeError('Refusing to overwrite '+str(zpath))
  with zipfile.ZipFile(zpath,'w',zipfile.ZIP_DEFLATED,compresslevel=9)as z:
   for f in sorted((target/'mod').rglob('*')):
    if f.is_file():z.write(f,mid+'/'+f.relative_to(target/'mod').as_posix())
  archive(target,assets/(repo+'-'+ver+'-source.zip'))
  module_meta.append({'id':mid,'repository':repo,'version':ver,'source':str(target),'assets':str(assets),'zip':zpath.name,'sha256':sha(zpath),'tests':tests})
archive(loader,out/('AzurLua-'+version+'-source.zip'))
metadata={'loader_source':str(loader),'loader_assets':str(out),'modules':module_meta};(stage/'prepared.json').write_text(json.dumps(metadata,ensure_ascii=False,indent=2),encoding='utf8')
print('PREPARED='+str(stage/'prepared.json'))
for repo in [loader]+[pathlib.Path(x['source'])for x in module_meta]:print('REPOSITORY='+str(repo))
