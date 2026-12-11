from pathlib import Path
import json,zipfile,subprocess,hashlib,shutil
root=Path.cwd();version='beta 0.15.0';repo=root/'work/github-docs';package=root/'outputs/porter-studio-build-beta0.15.0/package';out=root/'outputs'
manifest=json.loads((package/'app/installation.json').read_text(encoding='utf-8-sig'))
portable=out/f'oozys-Porter-Studio-Portable ({version}).zip'
with zipfile.ZipFile(portable,'w',zipfile.ZIP_DEFLATED,compresslevel=3) as z:
    for name in manifest['Files']:z.write(package/name,name)
source=out/f'oozys-Porter-Studio-Source ({version}).zip'
names=subprocess.check_output(['git','-C',str(repo),'ls-files','-z']).decode().split('\0')
with zipfile.ZipFile(source,'w',zipfile.ZIP_DEFLATED,compresslevel=3) as z:
    for name in names:
        if not name:continue
        p=repo/name
        if p.suffix.lower() in {'.blend','.glb','.gltf','.upk','.tfc','.wav','.rada','.binka','.mp3','.ogg','.pdb','.pyc','.pyo'}:continue
        if p.suffix.lower()=='.exe' and not name.startswith(('work/','recovery/unity-runtime/')):continue
        if '__pycache__' in p.parts or p.name=='FortniteInstaller.payload.zip':continue
        if p.is_file():z.write(p,name)
installer=out/f'oozys-Porter-Studio-Installer ({version}).exe';shutil.copy2(root/'outputs/porter-studio-build-beta0.15.0/installer'/installer.name,installer)
for p in [portable,source]:
    with zipfile.ZipFile(p) as z:assert z.testzip() is None
backup=Path.home()/'Desktop'/'oozys Fortnite Porter Source Backup';backup.mkdir(exist_ok=True);shutil.copy2(source,backup/source.name)
checks=out/f'oozys-Porter-Studio-SHA256 ({version}).txt'
checks.write_text('\n'.join(f'{hashlib.file_digest(p.open("rb"),"sha256").hexdigest()}  {p.name}' for p in [installer,portable,source])+'\n')
print(json.dumps({'installer':str(installer),'portableBytes':portable.stat().st_size,'sourceBytes':source.stat().st_size,'sourceBackup':str(backup/source.name)}))


