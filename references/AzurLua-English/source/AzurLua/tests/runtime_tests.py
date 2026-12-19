import json,pathlib,subprocess,sys,time
project=pathlib.Path(__file__).resolve().parents[1]
suite=project/'build'/('vm-tests-'+str(time.time_ns()))
def case(name,modules,disable=False,files=None):
    root=suite/name;(root/'runtime').mkdir(parents=True)
    (root/'runtime'/'bootstrap.lua').write_bytes((project/'runtime'/'bootstrap.lua').read_bytes())
    for mid,source,deps in modules:
        folder=root/'mods'/mid;folder.mkdir(parents=True)
        (folder/'mod.ini').write_text(f'[mod]\napi=azlua1\nid={mid}\nname={mid}\nentry=main.lua\ndepends={deps}\nenabled=true\n',encoding='utf8')
        (folder/'main.lua').write_text(source,encoding='utf8')
    for relative,source in (files or {}).items():
        path=root/'mods'/relative;path.parent.mkdir(parents=True,exist_ok=True);path.write_text(source,encoding='utf8')
    command=[str(project/'build'/'VMFixture.exe'),str(root)]
    if disable:command.append('disable')
    p=subprocess.run(command,capture_output=True,timeout=8)
    if p.returncode:raise AssertionError((name,p.returncode,p.stdout.decode('utf8','replace'),p.stderr.decode('utf8','replace')))
    status=json.loads((root/'status.json').read_text(encoding='utf8'));states={x['id']:x['state'] for x in status['mods']}
    return root,states
# Create a local module file before executing this case.
root=suite/'modules';(root/'runtime').mkdir(parents=True);(root/'runtime'/'bootstrap.lua').write_bytes((project/'runtime'/'bootstrap.lua').read_bytes())
for mid,deps,src in [('base','','return {answer=42}'),('child','base',"local x=require('part');return {on_start=function(ctx) assert(ctx.import('base').answer==42);ctx.write_state('proof.txt',x) end}")]:
 folder=root/'mods'/mid;folder.mkdir(parents=True);(folder/'mod.ini').write_text(f'[mod]\napi=azlua1\nid={mid}\nentry=main.lua\ndepends={deps}\nenabled=true\n');(folder/'main.lua').write_text(src)
(root/'mods'/'child'/'part.lua').write_text("return 'module-ok'")
p=subprocess.run([str(project/'build'/'VMFixture.exe'),str(root)],capture_output=True,timeout=8);assert p.returncode==0,p.stderr
assert (root/'state'/'child'/'proof.txt').read_text()=='module-ok'
print('PASS Lua dependency exports and mod-local require')
root,states=case('failure-isolation',[('bad',"return {on_start=function() error('intentional failure') end}",''),('healthy','return {}',''),('dependent','return {}','bad')])
assert states=={'bad':'failed','dependent':'blocked','healthy':'running'},states
log=''.join(p.read_text(encoding='utf8') for p in (root/'logs').glob('*.log'));assert log.count('intentional failure')==1,log
print('PASS Lua failed-start isolation and no automatic retry loop')
_,states=case('dependency-cycle',[('a','return {}','b'),('b','return {}','a')]);assert states=={'a':'blocked','b':'blocked'},states
print('PASS Lua cycle rejection')
_,states=case('require-traversal',[('bad',"require('../outside');return {}",'')]);assert states['bad']=='failed',states
print('PASS Lua require traversal rejection')
root,states=case('callback-budget',[('loop','return {on_tick=function() while true do end end}','')]);assert states['loop']=='failed',states
print('PASS Lua infinite callback is interrupted')
root,states=case('startup-rollback',[('bad',"return {on_start=function(ctx) ctx.write_state('state.txt','started');error('failed after side effect') end,on_stop=function(ctx) ctx.write_state('state.txt','restored') end}",'')])
assert (root/'state'/'bad'/'state.txt').read_text()=='restored'
print('PASS failed startup calls restoration')
root,states=case('retained-provider',[
 ('base',"return {on_stop=function(ctx) ctx.write_state('stopped.txt','unsafe stop') end}",''),
 ('child',"return {on_stop=function()return false end}",'base')],disable=True)
assert states['child']=='stop_failed',states
assert not (root/'state'/'base'/'stopped.txt').exists()
print('PASS a failed dependent stop retains its provider')
root,states=case('coroutine-budget',[('loop',"local co=coroutine.create(function()while true do end end);return {on_tick=function()local ok,err=coroutine.resume(co);assert(ok,err) end}",'')])
assert states['loop']=='failed',states
print('PASS coroutine callback budget')
root=suite/'locked-status';(root/'runtime').mkdir(parents=True)
(root/'runtime'/'bootstrap.lua').write_bytes((project/'runtime'/'bootstrap.lua').read_bytes())
folder=root/'mods'/'counter';folder.mkdir(parents=True)
(folder/'mod.ini').write_text('[mod]\napi=azlua1\nid=counter\nentry=main.lua\nenabled=true\n')
(folder/'main.lua').write_text("local n=0;return {on_tick=function(ctx)n=n+1;ctx.write_state('ticks.txt',n)end}")
p=subprocess.run([str(project/'build'/'VMFixture.exe'),str(root),'--lock-status'],capture_output=True,timeout=8)
assert p.returncode==0,(p.returncode,p.stderr)
assert int((root/'state'/'counter'/'ticks.txt').read_text())>=75
assert json.loads((root/'status.json').read_text())['runtime']=='ready'
log=''.join(p.read_text(encoding='utf8') for p in (root/'logs').glob('*.log'))
assert 'STATUS_WRITE_DEFERRED' in log,log
print('PASS locked status never stops Lua ticks and publication resumes after release')
print('Test evidence:',suite)
