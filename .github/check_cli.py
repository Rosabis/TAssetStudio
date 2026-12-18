"""Exercise published or managed CLI binaries with the generated Unity fixture."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET


def check(cli, fixture):
    with tempfile.TemporaryDirectory() as tmp:
        out = Path(tmp)
        clip = Path(str(fixture) + '.clip')
        subprocess.run([*cli, str(clip), '-t', 'AnimationClip', '-o', str(out / 'anim'), '--cache-dir', str(out)],
                       check=True, timeout=30)
        anim, = (out / 'anim').rglob('Walk.anim')
        yaml = anim.read_text(encoding='utf-8')
        assert '--- !u!74 &7400000' in yaml and 'path: "Root"' in yaml and 'value: {x: 1, y: 2, z: 3}' in yaml
        local = out / 'fixture.assets'
        local.write_bytes(fixture.read_bytes())
        fixture = local
        index = out / 'dependency-test.json'
        def run(*args, expected=0):
            result = subprocess.run([*cli, str(fixture), *map(str, args), '--cache-dir', str(out)],
                                    capture_output=True, timeout=30)
            assert result.returncode == expected, (args, result.stdout[-1600:], result.stderr[-500:])

        paths = out / 'paths.txt'
        paths.write_text('characters/fixture.assets', encoding='utf-8')
        run('-m', 'info', '--game', 'LoveAndDeepspace', '--resource-index', paths, '--save-asset-map', out / 'restored.json')
        restored = json.loads((out / 'restored.json').read_text(encoding='utf-8'))
        assert len(restored) == 2 and all(r['Container'] == 'characters/fixture.assets' for r in restored)
        run('-m', 'info', '--game', 'ArknightsEndfield', '--ai_file', paths, '--query', 'container=characters', '--save-asset-map', out / 'alias.json')
        assert len(json.loads((out / 'alias.json').read_text(encoding='utf-8'))) == 2
        run(out / 'maps', '--types', 'TextAsset', 'Mesh', '--map_op', 'Both', '--map_type', 'MessagePack',
            '--map_name', 'legacy', '--query', 'id=2')
        binary = out / 'maps' / 'legacy.map'
        cab = binary.with_suffix('.bin')
        assert binary.is_file() and cab.is_file()
        run(out / 'maps', '--types', 'TextAsset', '--map_op', 'AssetMap,Load', '--map_name', 'legacy',
            '--map_type', 'MessagePack', '--export_type', 'Raw', '--logger_flags', 'Info', 'Warning')
        assert len(list((out / 'maps').rglob('*.dat'))) == 1
        run(out / 'xml-legacy', '--types', 'TextAsset', '--structured', '--map_type', 'XML', '--keep_sprite_size')
        assert len(list((out / 'xml-legacy').rglob('assets.xml'))) == 1
        run(out / 'legacy', '--types', 'TextAsset', '--structured', '--map_type', 'JSON', '--group_assets', 'ByType',
            '--asset-map', binary, '--dependency-map', cab, '--silent')
        manifest, = (out / 'legacy').rglob('assets.json')
        rows = json.loads(manifest.read_text(encoding='utf-8'))['Assets']
        assert [int(r['PathID']) for r in rows] == [2]
        run('-m', 'info', '--map_name', '../bad', expected=2)
        run('--types', 'TextAsset', '--names', '^Test$', '--save-asset-map', out / 'filtered.json', '-m', 'info')
        assert [r['Name'] for r in json.loads((out / 'filtered.json').read_text(encoding='utf-8'))] == ['Test']
        for fmt, game in [('json', 'CODM'), ('xml', 'DBLegends')]:
            flag = '--save-dependency-map' if fmt == 'json' else '--dependency-map'
            query = ['--query', 'type=TextAsset;id=2'] if fmt == 'xml' else ['--query=type=TextAsset;minsize=8']
            subprocess.run([*cli, str(fixture), '-t', 'TextAsset', '-o', str(out / fmt), *query,
                            '--structured', fmt, '--game', game, '--cache-dir', str(out), flag, str(index)], check=True, timeout=30)
            manifest, = (out / fmt).rglob('assets.' + fmt)
            if fmt == 'json':
                rows = json.loads(manifest.read_text(encoding='utf-8'))['Assets']
            else:
                rows = [{field.tag: field.text for field in row} for row in ET.parse(manifest).getroot()]
            assert len(rows) == (1 if fmt == 'xml' else 2) and all(r['Status'] == 'Exported' for r in rows)
            item, = [r for r in rows if int(r['PathID']) == 2]
            assert (manifest.parent / item['Directory'] / 'Test.txt').read_bytes() == bytes.fromhex('0000000007000000')


if __name__ == '__main__':
    check(sys.argv[1:-1], Path(sys.argv[-1]).resolve())
