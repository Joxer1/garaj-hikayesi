#!/usr/bin/env python3
"""Quick archive/static smoke test. Doesn't start the Unity engine."""
from pathlib import Path
from xml.etree import ElementTree
import json, re, struct, wave
root=Path(__file__).resolve().parent.parent
assets=root/'Assets'/'ThirdParty'
models=list(assets.rglob("*.fbx"))
assert len(models)>=25, len(models)
for f in models:
    assert f.read_bytes().startswith(b'Kaydara FBX Binary'),f
for f in (assets/'Sound').glob('*.wav'):
    with wave.open(str(f)) as w:
        assert w.getnframes() > 100 and w.getframerate() >= 16000,f
manifest=json.loads((root/'Packages/manifest.json').read_text())
for module in ['animation','audio','imgui','jsonserialize','physics']:
    assert 'com.unity.modules.'+module in manifest['dependencies']
def prop(file,name):
    return re.search('^'+name+': (.+)$',file.read_text(),re.M).group(1)
script=root/'Assets/Scripts/DealerGame.cs'
scene=root/'Assets/Scenes/Garaj.unity'
assert prop(Path(str(script)+'.meta'),'guid') in scene.read_text()
assert prop(Path(str(scene)+'.meta'),'guid') in (root/'ProjectSettings/EditorBuildSettings.asset').read_text()
for f in ('Dealer','Customer'):
    data=(assets/'Quaternius'/f'{f}.fbx').read_bytes()
    for clip in (b'Idle',b'Walk',b'Clapping'):
        assert clip in data, (f,clip)
for car in ('Kenney/Car/hatchback-sports','Quaternius/Sedan','Quaternius/SUV','Quaternius/Sport'):
    assert (assets/(car+'.fbx')).is_file(),car
print(f'{len(models)} FBX valid headers, clip names present, 4 car paths, PCM audio, scene links and dependencies checked.')
