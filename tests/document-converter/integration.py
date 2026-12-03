"""Collaudo del motore distribuito: RTF, DOCX, indice aggiornato e nessuna pagina vuota aggiunta."""
from pathlib import Path
import argparse
import hashlib
import json
import struct
import subprocess
import tempfile
import zipfile
import zlib
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
W = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main'
def w(tag): return '{' + W + '}' + tag

def image_hex():
    # PNG sintetico di un pixel: nessun documento o immagine dell'utente nei test pubblici.
    def chunk(kind, data): return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 1, 1, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(b'\x00\x20\x80\xa0')) + chunk(b'IEND', b'')).hex()

def validate(path, pages, images):
    with zipfile.ZipFile(path) as z:
        doc = ET.fromstring(z.read('word/document.xml'))
        app = ET.fromstring(z.read('docProps/app.xml'))
        count = int(app.find('{http://schemas.openxmlformats.org/officeDocument/2006/extended-properties}Pages').text)
        assert count == pages, (path, count, pages)
        assert not list(doc.iter(w('tbl'))), 'Tabelle residue'
        assert len(list(doc.iter(w('drawing')))) == images, 'Figure mancanti o non rimosse'
        content = ''.join(n.text or '' for n in doc.iter(w('t')))
        assert '-123.45' in content and 'Geometria delle campate' in content
        for footer in [n for n in z.namelist() if n.startswith('word/footer') and n.endswith('.xml')]:
            xml = z.read(footer).decode()
            assert 'NUMPAGES' in xml and 'PAGE' in xml

def run(engine, directory):
    directory.mkdir(parents=True, exist_ok=True)
    source = directory / 'originale.rtf'
    rtf = (r'{\rtf1\ansi\deff0{\fonttbl{\f0 Arial;}}{\stylesheet{\s0\outlinelevel9 Normal;}{\s1\outlinelevel0 Titolo 1;}{\s2\outlinelevel1 Titolo 2;}}'
        r'\paperw11906\paperh16838\margl1000\margr1000'
        r'\pard\s1\outlinelevel0\b 1. Verifiche\b0\par\pard\s0\outlinelevel9 Testo originale RTF\par'
        r'\trowd\cellx3000\cellx6500\pard\intbl\s0\outlinelevel9 Nome\cell Valore\cell\row'
        r'\trowd\cellx3000\cellx6500\pard\intbl\s0\outlinelevel9 Carico\cell -123.45\cell\row'
        r'\pard\s0\outlinelevel9 Geometria\par{\pict\pngblip\picw1\pich1\picwgoal1200\pichgoal600 ' + image_hex() + r'}\par'
        r'\pard\s2\outlinelevel1 Geometria delle campate\par\pard\s0\outlinelevel9 Lunghezza 4,75 m\par'
        r'\pard\s1\outlinelevel0\b 2. Conclusioni\b0\par\pard\s0\outlinelevel9 Dati conservati.\par}')
    source.write_text(rtf, encoding='ascii'); digest = hashlib.sha256(source.read_bytes()).hexdigest()
    script = ROOT / 'tools/document-converter/convert_document.py'
    def execute(job, name):
        job_path = directory / (name + '.json'); result = directory / (name + '-result.json')
        job.update(workspace=str(directory), engine=str(engine), result=str(result))
        job_path.write_text(json.dumps(job), encoding='utf8')
        subprocess.run([str(engine / 'program/python.exe'), str(script), str(job_path)], check=True, timeout=180)
        return json.loads(result.read_text(encoding='utf8'))
    info = execute({'action': 'inspect', 'input': str(source)}, 'inspect')
    options = dict(add_cover=True, cover_title='OPERA DI PROVA\nCORPO D', cover_subtitle='ALLEGATO ALLA RELAZIONE DI CALCOLO\nFASCICOLO DEI CALCOLI', existing_cover='preserve', add_toc=True, toc_levels=3, remove_images=True, heading_page_break=True, left='Studio di prova', center='', right='Pagina {pagina} di {pagine}', font_size=7)
    output = directory / 'rtf.docx'
    result = execute(dict(action='convert', input=str(source), prepared=info['prepared'], output=str(output), options=options), 'rtf')
    assert result['tables_converted'] == 1 and result['images_removed'] == 1 and result['captions_removed'] == 1
    validate(output, 4, 0)
    # Il secondo passaggio riceve un DOCX già impaginato: copertina e indice non si duplicano.
    repeated = directory / 'ripetuto.docx'
    execute(dict(action='convert', input=str(output), prepared=str(output), output=str(repeated), options=options), 'ripetuto')
    validate(repeated, 4, 0)
    kept = directory / 'con-figure.docx'
    execute(dict(action='convert', input=info['prepared'], prepared=info['prepared'], output=str(kept), options={**options, 'add_cover': False, 'add_toc': False, 'remove_images': False}), 'con-figure')
    validate(kept, 2, 1)
    replaced = directory / 'sostituito.docx'
    execute(dict(action='convert', input=str(output), prepared=str(output), output=str(replaced), options={**options, 'existing_cover': 'replace'}), 'sostituito')
    validate(replaced, 4, 0)
    assert hashlib.sha256(source.read_bytes()).hexdigest() == digest
    print('PASS integrazione RTF/DOCX: colonne, immagini opzionali, copertina, TOC, 4/4/2/4 pagine, originali invariati', flush=True)
    import layout_integration
    layout_integration.run(engine,directory/'allineamento',Path(info['prepared']))

if __name__ == '__main__':
    parser = argparse.ArgumentParser(); parser.add_argument('--engine'); parser.add_argument('--runtime', default='artifacts/document-runtime'); parser.add_argument('--output', default='artifacts/document-integration')
    args = parser.parse_args()
    if args.engine: run(Path(args.engine).resolve(), Path(args.output).resolve())
    else:
        runtime = Path(args.runtime).resolve(); data = json.loads((runtime / 'runtime.json').read_text(encoding='utf8')); archive = runtime / data['archive']
        with archive.open('rb') as stream: assert hashlib.file_digest(stream, 'sha256').hexdigest() == data['sha256']
        with tempfile.TemporaryDirectory(prefix='TA-MotoreTest-') as temporary:
            engine = Path(temporary)
            with zipfile.ZipFile(archive) as z: z.extractall(engine)
            run(engine, Path(args.output).resolve())
