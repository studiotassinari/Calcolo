"""Prepara il motore Writer privato, verificato e incluso nel setup (nessuna installazione di Office)."""
from pathlib import Path
import argparse
import ctypes as C
from ctypes import wintypes as W
import hashlib
import json
import shutil
import subprocess
import urllib.request
import zipfile

VERSION = '26.8.3'
MSI_SHA = '0e6918c273eabbdbbd800ee0dacbbf130a14c13c2e4cec861b06dd59e015bf94'
URL = 'https://download.documentfoundation.org/libreoffice/stable/26.8.3/win/x86_64/LibreOffice_26.8.3_Win_x86-64.msi'

def sha(path):
    with path.open('rb') as stream: return hashlib.file_digest(stream, 'sha256').hexdigest()

def extract(package, work):
    """Estrae i file del prodotto dal cabinet MSI; non esegue azioni dell'installer."""
    import _msi
    raw = work / 'cab-files'; raw.mkdir(parents=True, exist_ok=True)
    destination = work / 'extracted'; destination.mkdir(exist_ok=True)
    cabinet = work / 'libreoffice1.cab'
    dll = C.WinDLL('msi')
    dll.MsiOpenDatabaseW.argtypes = [W.LPCWSTR, W.LPCWSTR, C.POINTER(W.UINT)]
    dll.MsiDatabaseOpenViewW.argtypes = [W.UINT, W.LPCWSTR, C.POINTER(W.UINT)]
    dll.MsiViewExecute.argtypes = [W.UINT, W.UINT]
    dll.MsiViewFetch.argtypes = [W.UINT, C.POINTER(W.UINT)]
    dll.MsiRecordReadStream.argtypes = [W.UINT, W.UINT, C.c_void_p, C.POINTER(W.DWORD)]
    dbh, view, record = W.UINT(), W.UINT(), W.UINT()
    def check(code):
        if code: raise RuntimeError('Estrazione MSI fallita: ' + str(code))
    try:
        check(dll.MsiOpenDatabaseW(str(package), None, C.byref(dbh)))
        check(dll.MsiDatabaseOpenViewW(dbh, "SELECT `Data` FROM `_Streams` WHERE `Name`='libreoffice1.cab'", C.byref(view)))
        check(dll.MsiViewExecute(view, 0)); check(dll.MsiViewFetch(view, C.byref(record)))
        with cabinet.open('wb') as output:
            buffer = C.create_string_buffer(1024 * 1024)
            while True:
                count = W.DWORD(len(buffer)); check(dll.MsiRecordReadStream(record, 1, buffer, C.byref(count)))
                if not count.value: break
                output.write(buffer.raw[:count.value])
    finally:
        for handle in (record, view, dbh):
            if handle.value: dll.MsiCloseHandle(handle)
    subprocess.run(['expand.exe', '-F:*', str(cabinet), str(raw)], check=True, stdout=subprocess.DEVNULL)
    db = _msi.OpenDatabase(str(package), 0)
    def rows(sql):
        v = db.OpenView(sql); v.Execute(None)
        while (r := v.Fetch()) is not None: yield [r.GetString(i) for i in range(1, r.GetFieldCount() + 1)]
    dirs = {r[0]: (r[1], r[2]) for r in rows('SELECT * FROM Directory')}
    components = {r[0]: r[2] for r in rows('SELECT * FROM Component')}
    def directory(key):
        if key in ('TARGETDIR', ''): return destination
        parent, name = dirs[key]; name = name.split(':')[0].split('|')[-1]
        base = directory(parent)
        return base if name == '.' else base / name
    for fileid, component, name, size, *_ in rows('SELECT * FROM File'):
        target = (directory(components[component]) / name.split('|')[-1]).resolve()
        if not target.is_relative_to(destination.resolve()): raise ValueError('Percorso MSI esterno')
        # Le DLL dei prerequisiti System64 non fanno parte del motore privato.
        if 'LibreOffice' not in target.relative_to(destination).parts: continue
        target.parent.mkdir(parents=True, exist_ok=True); shutil.copyfile(raw / fileid, target)
        if target.stat().st_size != int(size): raise ValueError('File MSI incompleto')
    return destination / 'LibreOffice'

def build(args):
    output = Path(args.output).resolve(); output.mkdir(parents=True, exist_ok=True)
    work = Path(args.work).resolve(); work.mkdir(parents=True, exist_ok=True)
    archive = output / ('LibreOffice-' + VERSION + '.zip'); manifest = output / 'runtime.json'
    if archive.exists() and manifest.exists():
        data = json.loads(manifest.read_text())
        if data.get('msi_sha256') == MSI_SHA and data.get('sha256') == sha(archive):
            print('Motore documenti già verificato.', flush=True); return
    if args.existing:
        engine = Path(args.existing).resolve()
    else:
        package = Path(args.msi).resolve() if args.msi else work / Path(URL).name
        if not package.exists():
            print('Download del motore documenti ufficiale…', flush=True)
            urllib.request.urlretrieve(URL, package)
        if sha(package) != MSI_SHA: raise ValueError('Impronta del pacchetto LibreOffice non valida')
        engine = extract(package, work)
    # Il launcher Python richiede queste DLL anche nella sottocartella del proprio interprete.
    python_bin = next((engine / 'program').glob('python-core-*/bin'))
    for source in (engine / 'program').glob('python3*.dll'): shutil.copyfile(source, python_bin / source.name)
    subprocess.run([str(engine / 'program/python.exe'), '-c', 'import uno; print("PASS motore UNO")'], check=True)
    print('Compressione del motore documenti…', flush=True)
    with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for path in sorted(engine.rglob('*')):
            if not path.is_file() or '__pycache__' in path.parts: continue
            info = zipfile.ZipInfo(path.relative_to(engine).as_posix(), date_time=(2000, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED; info.external_attr = 0o100644 << 16
            with path.open('rb') as source, z.open(info, 'w') as target: shutil.copyfileobj(source, target)
    data = {'version': VERSION, 'archive': archive.name, 'sha256': sha(archive), 'msi_sha256': MSI_SHA, 'source': URL}
    manifest.write_text(json.dumps(data, indent=2), encoding='utf-8')
    print('Motore pronto: ' + str(archive.stat().st_size) + ' byte', flush=True)

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', default='artifacts/document-runtime')
    parser.add_argument('--work', default='artifacts/document-build')
    parser.add_argument('--msi'); parser.add_argument('--existing')
    build(parser.parse_args())
