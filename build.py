"""Build the two Tizen services and their menus from a private working copy."""
from argparse import ArgumentParser
from hashlib import sha256
from ipaddress import IPv4Address
from pathlib import Path
from tempfile import TemporaryDirectory
from xml.etree import ElementTree
from zipfile import ZipFile
import json
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parent
LOCAL = ROOT / ".local"
TV, WLED, MQTT = "192.0.2.10", "192.0.2.20", "192.0.2.30"


def arguments():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--example", action="store_true", help="Build offline with documentation IPs")
    for option in ("tv", "wled", "mqtt"):
        parser.add_argument("--" + option, type=IPv4Address)
    args = parser.parse_args()
    hosts = [args.tv, args.wled, args.mqtt]
    if args.example:
        if any(hosts):
            parser.error("--example cannot be combined with addresses")
        return {TV: TV, WLED: WLED, MQTT: MQTT}
    if not all(hosts):
        parser.error("Provide --tv, --wled and --mqtt or use --example")
    if any(ip.is_unspecified or ip.is_loopback or ip.is_multicast for ip in hosts):
        parser.error("Use LAN device addresses")
    return dict(zip((TV, WLED, MQTT), map(str, hosts)))


def stage(folder, addresses):
    for name in ("Frame-Control", "Frame-Licht", "HomeAssistant"):
        shutil.copytree(ROOT / name, folder / name, ignore=shutil.ignore_patterns(
            "obj", "bin", "Pakete", ".local", "Signiert-*", "__pycache__", "node_modules",
            "config.json", "*.key", "*.pfx", "*.p12", "*.pem", "*.wgt", "*.tpk"))
    for file in folder.rglob("*"):
        if file.suffix not in (".ps1", ".cs", ".json", ".yaml", ".cjs"):
            continue
        data = file.read_bytes()
        for example, actual in addresses.items():
            data = data.replace(example.encode(), actual.encode())
        file.write_bytes(data)
    native = folder / "Frame-Licht/ambilight/native/libtzcapturec.so"
    if sha256(native.read_bytes()).hexdigest() != Path(str(native) + ".sha256").read_text().split()[0]:
        raise ValueError("Unexpected native library checksum")


def main():
    addresses = arguments()
    LOCAL.mkdir(exist_ok=True, mode=0o700)
    with TemporaryDirectory(dir=LOCAL) as temp:
        stage_dir = Path(temp)
        stage(stage_dir, addresses)
        light = stage_dir / "Frame-Licht"
        control = stage_dir / "Frame-Control"
        subprocess.run([sys.executable, "ambilight/build-settings-wgt.py"], cwd=light, check=True)
        subprocess.run(["dotnet", "build", "ambilight/QuietAmbilight.csproj", "-c", "Release"],
                       cwd=light, check=True)
        subprocess.run([sys.executable, "build.py"], cwd=control, check=True)

        packages = [
            light / "ambilight/bin/Release/tizen60/org.frame.ambilight-0.3.2.tpk",
            light / ".local/artifacts/FrameLicht-0.3.1-unsigned.wgt",
            control / "bin/Release/tizen60/org.frame.control-1.0.2.tpk",
            stage_dir / ".local/FrameControl-1.0.0.wgt",
        ]
        for package in packages:
            with ZipFile(package) as z:
                if z.testzip():
                    raise ValueError("Invalid archive")
                if package.suffix == ".tpk":
                    manifest = ElementTree.fromstring(z.read("tizen-manifest.xml"))
                    if manifest.attrib["api-version"] != "6.0" or len(z.read("res/settings.key").strip()) != 64:
                        raise ValueError("Invalid Tizen service")
                else:
                    ElementTree.fromstring(z.read("config.xml"))
        with ZipFile(packages[0]) as z:
            cfg = json.loads(z.read("res/config.json"))
            if cfg["outputEnabled"] or cfg["mqttEnabled"] or cfg["mqttPassword"] or cfg["mqttUsername"]:
                raise ValueError("Configuration must start disabled and without credentials")
            if cfg["wledIp"] != addresses[WLED] or cfg["mqttHost"] != addresses[MQTT]:
                raise ValueError("Check configured hosts")
        dest = LOCAL / ("example" if addresses[TV] == TV else "build")
        for package in packages:
            group = "Frame-Licht" if package.is_relative_to(light) else "Frame-Control"
            location = dest / group / "Pakete"
            location.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(package, location / package.name)
        for helper in ("Einrichten.ps1", "LED-Test.ps1", "LED-Test-starten.cmd"):
            shutil.copyfile(light / helper, dest / "Frame-Licht" / helper)
        shutil.copytree(stage_dir / "HomeAssistant", dest / "HomeAssistant", dirs_exist_ok=True)
        print("Verified four packages in", dest)
        print("TV installation requires Samsung signatures. Keep local builds private.")


if __name__ == "__main__":
    main()
