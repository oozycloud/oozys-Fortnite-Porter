"""Publish a tested local build using the user's existing GitHub Git credential."""
import os,sys,json,subprocess,hashlib,urllib.request,urllib.error,urllib.parse,http.client
from pathlib import Path
version=sys.argv[1];assert all(part.isdigit() for part in version.split('.')) and len(version.split('.'))==3
repo='oozycloud/oozys-Fortnite-Porter';tag='beta-'+version
credential=subprocess.run(['git','credential','fill'],input='protocol=https\nhost=github.com\n\n',text=True,capture_output=True,check=True,env=dict(os.environ,GIT_TERMINAL_PROMPT='0',GCM_INTERACTIVE='Never'))
token=dict(line.split('=',1) for line in credential.stdout.splitlines() if '=' in line)['password']
headers={'Authorization':'Bearer '+token,'Accept':'application/vnd.github+json','X-GitHub-Api-Version':'2022-11-28','User-Agent':'porter-studio-release'}
def api(method,path,data=None):
 request=urllib.request.Request('https://api.github.com/repos/'+repo+path,data=json.dumps(data).encode() if data is not None else None,headers=headers|({'Content-Type':'application/json'} if data is not None else {}),method=method)
 with urllib.request.urlopen(request,timeout=60) as response:return json.load(response) if response.status!=204 else None
releases=api('GET','/releases?per_page=100');release=next((r for r in releases if r['tag_name']==tag),None)
if release is None:
 commit=subprocess.check_output(['git','-C','work/github-docs','rev-parse','HEAD'],text=True).strip()
 release=api('POST','/releases',{'tag_name':tag,'target_commitish':commit,'name':"oozy's porter studio beta "+version,'body':Path('docs/releases/beta-'+version+'.md').read_text(encoding='utf-8'),'draft':True,'prerelease':True})
elif release['draft']:
 commit=subprocess.check_output(['git','-C','work/github-docs','rev-parse','HEAD'],text=True).strip()
 release=api('PATCH','/releases/'+str(release['id']),{'tag_name':tag,'target_commitish':commit,'body':Path('docs/releases/beta-'+version+'.md').read_text(encoding='utf-8')})
print('Prepared release',tag,flush=True)
assets={a['name']:a for a in release['assets']}
def normalized(name):return name.replace(' (beta ','.beta.').replace(')','')
def upload(path,name=None,label=None):
 name=normalized(name or path.name);digest='sha256:'+hashlib.file_digest(path.open('rb'),'sha256').hexdigest();existing=assets.get(name)
 if existing:
  if existing['size']==path.stat().st_size and (not existing.get('digest') or existing['digest']==digest) and existing['state']=='uploaded':return existing
  if not release['draft']:raise RuntimeError('Published asset differs: '+name)
  api('DELETE','/releases/assets/'+str(existing['id']))
 url=urllib.parse.urlsplit(release['upload_url'].split('{')[0]);assert url.scheme=='https' and url.hostname=='uploads.github.com'
 connection=http.client.HTTPSConnection(url.hostname,timeout=120);connection.putrequest('POST',url.path+'?name='+urllib.parse.quote(name))
 for key,value in headers.items():connection.putheader(key,value)
 connection.putheader('Content-Type','application/octet-stream');connection.putheader('Content-Length',str(path.stat().st_size));connection.endheaders()
 sent=0;next_report=32*1024*1024
 with path.open('rb') as stream:
  while block:=stream.read(1024*1024):
   connection.send(block);sent+=len(block)
   if sent>=next_report:print('Uploading',name,str(sent//1048576)+'/'+str(path.stat().st_size//1048576)+' MB',flush=True);next_report+=32*1024*1024
 response=connection.getresponse();body=response.read();status=response.status;connection.close()
 if status!=201:raise RuntimeError('Asset upload HTTP '+str(status)+': '+name)
 asset=json.loads(body);assert asset['size']==path.stat().st_size and asset['state']=='uploaded'
 if asset.get('digest'):assert asset['digest']==digest
 if label:asset=api('PATCH','/releases/assets/'+str(asset['id']),{'label':label})
 assets[asset['name']]=asset;print('Uploaded',asset['name'],flush=True);return asset
files=[Path('outputs')/f'oozys-Porter-Studio-{kind} (beta {version}).{extension}' for kind,extension in [('Installer','exe'),('Portable','zip'),('Source','zip')]]
checks=[]
for file in files:
 asset=upload(file,label=file.name);checks.append(hashlib.file_digest(file.open('rb'),'sha256').hexdigest()+'  '+asset['name'])
checksum=Path('recovery')/f'release-SHA256-beta-{version}.txt';checksum.write_text('\n'.join(checks)+'\n');upload(checksum,name=f'oozys-Porter-Studio-SHA256 (beta {version}).txt')
verified=api('GET','/releases/'+str(release['id']));assert len(verified['assets'])>=4 and all(assets[normalized(f.name)]['size']==f.stat().st_size for f in files)
if release['draft']:release=api('PATCH','/releases/'+str(release['id']),{'tag_name':tag,'draft':False,'prerelease':True})
print('PUBLISHED',release['html_url'],flush=True)
Path('recovery/published-beta'+version+'.json').write_text(json.dumps({'url':release['html_url'],'assets':[{'name':a['name'],'size':a['size'],'url':a['browser_download_url']} for a in release['assets']]},indent=2))
