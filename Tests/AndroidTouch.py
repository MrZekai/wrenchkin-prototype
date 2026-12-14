"""Install the shipped ARM64 APK, tap Android's display and capture the composited screen."""
import base64
import os
from pathlib import Path
import re
import subprocess as sp
import time

sdk = Path(os.environ['ANDROID_HOME'])
os.environ['PATH'] = str(sdk/'platform-tools') + os.pathsep + os.environ['PATH']
out = Path('device-results')
out.mkdir(exist_ok=True)
package = 'com.bangiapps.wrenchkin.fener'
image = 'system-images;android-35;google_apis;x86_64'
tools = sdk / 'cmdline-tools/latest/bin'


def adb(*args, timeout=45):
    return sp.check_output(['adb', *map(str, args)], timeout=timeout).decode().strip()


def logs():
    return adb('logcat', '-d', '-s', 'Unity', 'AndroidRuntime', 'DEBUG')


def capture(name):
    path = out / (name + '.png')
    path.write_bytes(sp.check_output(['adb', 'exec-out', 'screencap', '-p'], timeout=25))
    import sys
    sys.path.insert(0,str(Path('screen-tools').absolute()))
    from PIL import Image
    import io
    frame=Image.open(path).convert("RGB")
    frame.thumbnail((400,240))
    buf=io.BytesIO()
    frame.save(buf, 'JPEG')
    thumb=buf.getvalue()
    data = base64.b64encode(thumb).decode()
    for i in range(0,len(data),2500):
        print('DeviceFrame', name, i, data[i:i+2500], flush=True)


def wait(stage):
    deadline = time.monotonic() + 50
    while time.monotonic() < deadline:
        log = logs()
        match = re.search(r'SERA_CHECK '+stage+r' (\d+) (\d+)', log)
        if match:
            print(match[0], flush=True)
            return match.groups()
        if 'beginning of crash' in log or 'FATAL EXCEPTION' in log or 'Fatal signal' in log:
            break
        time.sleep(.4)
    raise RuntimeError('Did not reach '+stage)


def play():
    for _ in range(80):
        if emu.poll() is not None:
            raise RuntimeError('Emulator stopped')
        if 'emulator-' in adb('devices'):
            break
        time.sleep(1)
    adb('wait-for-device',timeout=30)
    for _ in range(150):
        if adb('shell','getprop','sys.boot_completed')=='1':
            break
        time.sleep(2)
    else:
        raise RuntimeError('Boot timeout')
    print(adb('shell','getprop','ro.product.cpu.abilist'), flush=True)
    adb('shell','wm','size','720x1600')
    adb('shell','wm','density','280')
    adb('shell','settings','put','system','accelerometer_rotation','0')
    adb('shell','settings','put','system','user_rotation','1')
    adb('shell','input','keyevent','82')
    adb('shell','svc','power','stayon','true')
    adb('shell','settings','put','system','screen_off_timeout','1800000')
    print(adb('install','-r','Wrenchkin.apk',timeout=120))
    adb('shell','settings','put','secure','immersive_mode_confirmations','confirmed')
    adb('logcat','-c')
    print(adb('shell','monkey','-p',package,'1'))
    time.sleep(16)
    capture('launch')
    print(adb('shell','dumpsys','window','displays').split('mCurrentFocus=')[-1][:230])
    import xml.etree.ElementTree as ET
    if 'SERA_CHECK ready' not in logs():
        try:
            adb('shell','uiautomator','dump','/sdcard/view.xml')
            xml=ET.fromstring(adb('shell','cat','/sdcard/view.xml'))
            nodes=list(xml.iter('node'))
            print([n.get('text','')[:180] for n in nodes if n.get('text')][:12])
            for node in nodes:
                if node.get('text')=='Got it' and any(n.get('text')=='Viewing full screen' for n in nodes):
                    x,y,u,v=map(int,re.findall(r'\d+',node.get('bounds')))
                    adb('shell','input','tap',(x+u)//2,(y+v)//2)
                    break
        except (sp.SubprocessError,ET.ParseError):
            print('No accessibility tree')
    for stage in ['ready','moved','ada','beside','blink1','blink2','route','near','opened']:
        xy = wait(stage)
        time.sleep(1.5 if stage in ('ready','moved','ada','opened') else .5)
        if stage in ('ready','moved','ada','route','opened'):
            capture(stage)
        if stage == 'moved':
            mx, my = wait('mote')
            rx, ry = xy
            adb('shell','input','swipe',mx,my,rx,ry,700)
        elif stage != 'opened':
            adb('shell','input','tap',*xy)
    assert not re.search(r'Unity\s*:\s*\w+Exception:',logs()), 'Unity exception logged'


sp.run(['python3','-m','pip','install','--target','screen-tools','pillow'],check=True)
sp.run(['sudo','chgrp',str(os.getgid()),'/dev/kvm'],check=True)
sp.run(['sudo','chmod','g+rw','/dev/kvm'],check=True)
sp.run([tools/'sdkmanager','platform-tools','emulator',image],check=True,stdout=sp.DEVNULL)
avd_home=Path.home()/'.android/avd'
avd_home.mkdir(parents=True,exist_ok=True)
os.environ['ANDROID_AVD_HOME']=str(avd_home)
sp.run([tools/'avdmanager','create','avd','-f','-n','Sera','-k',image,'-d','pixel_5'],input=b'no\n',check=True)
avds = [p.parent for p in Path.home().rglob('Sera.ini') if p.is_file()]
if avds:
    os.environ['ANDROID_AVD_HOME']=str(avds[0])
names=sp.check_output([sdk/'emulator/emulator','-list-avds']).decode()
print(names,flush=True)
assert 'Sera' in names, 'AVD not created'
adb('start-server')
with (out/'boot.log').open('w') as log:
    emu=sp.Popen([sdk/'emulator/emulator','@Sera','-no-window','-no-audio','-no-boot-anim',
                  '-no-snapshot','-gpu','swiftshader_indirect','-memory','4096'],stdout=log,stderr=sp.STDOUT)
    try:
        play()
    finally:
        try:
            print((out/'boot.log').read_text()[-1000:])
            if emu.poll() is not None:
                raise RuntimeError('Emulator exited')
            record=logs()
            (out/'unity.log').write_text(record)
            print(record[-5000:])
            capture('last')
        finally:
            emu.terminate()
