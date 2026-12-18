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
        local = out / 'fixture.assets'
        local.write_bytes(fixture.read_bytes())
        fixture = local
        index = out / 'dependency-test.json'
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
