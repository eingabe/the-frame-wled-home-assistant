from pathlib import Path
import secrets,zipfile,subprocess
root=Path(__file__).resolve().parent
local=root.parent/".local"
local.mkdir(exist_ok=True)
key=local/"ctrl.key"
if not key.exists():key.write_text(secrets.token_hex(32))
with zipfile.ZipFile(local/"FrameControl-1.0.0.wgt","w",zipfile.ZIP_DEFLATED) as z:
    for fn in ["index.html","style.css","app.js","icon.png","config.xml"]:z.write(root/"ui"/fn,fn)
subprocess.run(["dotnet","build","FrameControl.csproj","-c","Release"],cwd=root,check=True)
