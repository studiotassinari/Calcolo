"""Percorso rapido per RTF tabulati: valida il formato e conserva i byte esterni alle tabelle."""
from pathlib import Path
import collections
import hashlib
import json
import re
import textwrap
import time

ROOT = Path(__file__).resolve().parent.parent
SOURCE = None
# Courier New: 5,5 punti (11 mezzi punti), passo fisso di 0,6 em = 66 twip.
FONT_HALF_POINTS = 11
CHARACTER_TWIPS = 66
ROW = re.compile(rb'\{\\trowd\b.*?\\row\}', re.S)
TOKEN = re.compile(r"\\([a-zA-Z]+)(-?\d+)? ?|\\'([0-9a-fA-F]{2})|\\([^a-zA-Z])|([{}])|([^\\{}\r\n]+)|([\r\n])")
DESTINATIONS = {'fonttbl','colortbl','stylesheet','info','pict','object','fldinst','header','footer'}

def read_cells(fragment):
    state = {'uc': 1, 'skip': False, 'align': 'left', 'codec': 'cp1252'}
    stack, cells, chars = [], [], []
    skip_chars = 0
    def put(value):
        nonlocal skip_chars
        if state['skip']:
            return
        if skip_chars:
            n = min(len(value), skip_chars)
            value = value[n:]
            skip_chars -= n
        chars.append(value)
    for m in TOKEN.finditer(fragment.decode('latin1')):
        word, arg, hexchar, symbol, brace, literal, newline = m.groups()
        if brace == '{':
            stack.append(state.copy())
        elif brace == '}':
            state = stack.pop()
        elif word:
            if word in DESTINATIONS:
                state['skip'] = True
            elif word == 'uc':
                state['uc'] = int(arg)
            elif word == 'u' and not state['skip']:
                chars.append(chr(int(arg) & 0xffff))
                skip_chars = state['uc']
            elif word == 'ansicpg':
                state['codec'] = 'cp' + arg
            elif word in ('ql', 'qc', 'qr'):
                state['align'] = {'ql':'left','qc':'center','qr':'right'}[word]
            elif word in ('par','line'):
                put('\n')
            elif word == 'tab':
                put('    ')
            elif word == 'cell' and not state['skip']:
                cells.append({'text': ''.join(chars).strip(), 'align':state['align']})
                chars = []
            elif word in ('emdash','endash','bullet','lquote','rquote','ldblquote','rdblquote'):
                put({'emdash':'—','endash':'–','bullet':'•','lquote':'‘','rquote':'’','ldblquote':'“','rdblquote':'”'}[word])
        elif hexchar:
            put(bytes([int(hexchar,16)]).decode(state['codec']))
        elif symbol:
            if symbol == '*':
                state['skip'] = True
            elif symbol in '{}\\':
                put(symbol)
            elif symbol == '~':
                put('\u00a0')
            elif symbol == '_':
                put('\u2011')
        elif literal:
            put(literal.encode('latin1').decode(state['codec']))
    assert not stack
    assert not ''.join(chars).strip(), repr(chars)
    return cells

def parse_source(data):
    matches = list(ROW.finditer(data))
    assert len(matches) == len(re.findall(rb'\\row\b',data))
    tables = []
    previous_end = 0
    current = None
    for m in matches:
        raw = m[0]
        assert len(re.findall(rb'\\trowd\b',raw)) == 2
        assert not re.search(rb'\\(?:nest\w+|clm\w+|clvm\w+|bin|pict|shp|field)\b',raw)
        contents = re.search(rb'(\{\\intbl.*?)\r\n\{\\trowd',raw,re.S)
        assert contents
        cells = read_cells(contents[1].strip())
        assert len(cells) == len(re.findall(rb'\\cell\b',raw))
        header = b'\\trhdr' in raw
        # Una nuova intestazione con un diverso numero di colonne avvia una tabella distinta.
        new = current is None or data[previous_end:m.start()].strip()
        new = new or len(cells) != len(current['rows'][-1]['cells'])
        new = new or (header and not current['rows'][-1]['header'])
        if new:
            current = {'start':m.start(), 'end':m.end(), 'rows':[]}
            tables.append(current)
        current['rows'].append({'header':header,'cells':cells})
        current['end'] = m.end()
        previous_end = m.end()
    assert sum(len(r['cells']) for t in tables for r in t['rows']) == len(re.findall(rb'\\cell\b',data))
    return tables

def rtf_escape(text):
    result = []
    for c in text:
        if c in '\\{}':
            result.append('\\'+c)
        elif 32 <= ord(c) < 127:
            result.append(c)
        else:
            for i in range(0,len(c.encode('utf-16le')),2):
                unit = int.from_bytes(c.encode('utf-16le')[i:i+2],'little')
                result.append('\\u%d?' % (unit if unit<32768 else unit-65536))
    return ''.join(result).encode('ascii')

def format_table(table, limit=161, allow_body_wrap=False):
    rows = table['rows']
    n = len(rows[0]['cells'])
    preferred = [max(1,max(len(line) for r in rows for line in r['cells'][c]['text'].split('\n'))) for c in range(n)]
    # Nel percorso rapido i dati rimangono sulla stessa riga; la conversione DOCX può abilitare l'a capo.
    minimum = [max([len(line) for r in rows if not r['header'] and not allow_body_wrap for line in r['cells'][c]['text'].split('\n')]+[1]) for c in range(n)]
    delimiter = ' | ' if sum(minimum)+3*(n-1) <= limit else '|'
    budget = limit - len(delimiter)*(n-1)
    assert sum(minimum) <= budget, 'Dati troppo larghi per lo spazio disponibile senza andare a capo'
    widths = minimum.copy()
    while sum(widths) < min(budget,sum(preferred)):
        candidates = [i for i in range(n) if widths[i]<preferred[i]]
        assert candidates
        # Assegna lo spazio disponibile prima alle intestazioni che richiedono più righe.
        c = max(candidates,key=lambda i:(preferred[i]/widths[i],preferred[i]-widths[i]))
        widths[c] += 1
    lines, spans, wrapped_headers = [], [], 0
    for row in rows:
        cell_lines = []
        for c, cell in enumerate(row['cells']):
            segments = []
            for line in cell['text'].split('\n'):
                segments.extend(textwrap.wrap(line,widths[c],break_long_words=True,break_on_hyphens=False,replace_whitespace=False,drop_whitespace=True) or [''])
            assert re.sub(r'\s+','', ''.join(segments)) == re.sub(r'\s+','',cell['text'])
            if len(segments)>len(cell['text'].split('\n')):
                assert row['header'] or allow_body_wrap, 'Unexpected body wrapping'
                wrapped_headers += 1
            cell_lines.append(segments)
        start = len(lines)
        for k in range(max(map(len,cell_lines))):
            parts = []
            for c, (cell, segments) in enumerate(zip(row['cells'],cell_lines)):
                value = segments[k] if k<len(segments) else ''
                align = cell['align']
                parts.append(value.rjust(widths[c]) if align=='right' else value.center(widths[c]) if align=='center' else value.ljust(widths[c]))
            line = delimiter.join(parts)
            assert len(line) <= limit
            lines.append(line)
        spans.append([start,len(lines)])
    # Ricostruisce tutte le celle per rilevare spostamenti di colonna o perdita di valori.
    offsets = []
    pos = 0
    for width in widths:
        offsets.append(pos)
        pos += width+len(delimiter)
    for row,(start,end) in zip(rows,spans):
        for c,cell in enumerate(row['cells']):
            rebuilt = ''.join(line[offsets[c]:offsets[c]+widths[c]].strip() for line in lines[start:end])
            assert re.sub(r'\s+','',rebuilt) == re.sub(r'\s+','',cell['text'])
    # Le tre righe sono testo semplice. La seconda segue tutte le righe dell'intestazione,
    # compresi gli a capo; senza marcatura esplicita si considera intestazione la prima riga.
    header_rows = 0
    for row in rows:
        if not row['header']: break
        header_rows += 1
    header_end = spans[max(1,header_rows)-1][1]
    rule = '-' * len(lines[0])
    lines = [rule] + lines[:header_end] + [rule] + lines[header_end:] + [rule]
    spans = [(start+1+(start>=header_end), end+1+(start>=header_end)) for start,end in spans]
    prefix = rb'{\pard\plain\s0\f2\fs11\b0\i0\ulnone\cf0\highlight0\nosupersub\charscalex100\expnd0\expndtw0\kerning0\lang1040\ql\li0\ri0\fi0\sb0\sa0\sl150\slmult0\nowidctlpar\keep0\keepn0\uc1 '
    encoded = prefix + b'\r\n' + b''.join(rtf_escape(line)+b'\\par\r\n' for line in lines) + b'}'
    table.update({'widths':widths,'delimiter':delimiter,'lines':lines,'spans':spans,'wrapped_headers':wrapped_headers,'header_lines':header_end})
    return encoded

def convert(data,tables):
    # Il percorso rapido ammette una sola sezione: usa i margini effettivi del documento.
    preamble = data[:tables[0]['start']] if tables else data
    def setting(name, default):
        found = re.search(rb'\\'+name+rb'(-?\d+)\b',preamble)
        return int(found[1]) if found else default
    width = setting(b'paperw',12240)-setting(b'margl',1800)-setting(b'margr',1800)-setting(b'gutter',0)
    limit = max(20,width//CHARACTER_TWIPS-1)
    pieces = []
    last = 0
    outside_input, outside_output = hashlib.sha256(),hashlib.sha256()
    for table in tables:
        unchanged = data[last:table['start']]
        outside_input.update(unchanged)
        pieces.append(unchanged)
        outside_output.update(pieces[-1])
        pieces.append(format_table(table,limit))
        last = table['end']
    pieces.append(data[last:])
    outside_input.update(data[last:])
    outside_output.update(pieces[-1])
    output = b''.join(pieces)
    assert outside_input.digest() == outside_output.digest()
    assert not re.search(rb'\\(?:trowd|cell|row)\b',output)
    # Le definizioni degli stili originali restano nel file, anche quando non sono più utilizzate.
    assert all(m.start()<output.index(b'\\paperw') for m in re.finditer(rb'\\intbl\b',output))
    assert output.count(b'\\pict') == data.count(b'\\pict')
    return output
