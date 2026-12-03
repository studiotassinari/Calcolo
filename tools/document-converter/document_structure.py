"""Copertina e sommario OOXML: modifiche circoscritte alle pagine introduttive."""
import copy
import math
import re
import uuid
import xml.etree.ElementTree as ET

W = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main'
NS = {'w': W}
def w(tag): return '{' + W + '}' + tag
def text(node): return ''.join(n.text or '' for n in node.iter(w('t'))).strip()
def prop(node, path, default=''):
    value = node.find(path, NS)
    return value.get(w('val'), default) if value is not None else default
def el(tag, **attrs): return ET.Element(w(tag), {w(k): str(v) for k, v in attrs.items()})

def heading_level(p, levels):
    direct = prop(p, 'w:pPr/w:outlineLvl')
    if direct: return int(direct) + 1 if int(direct) < 9 else None
    return levels.get(prop(p, 'w:pPr/w:pStyle'))

def first_chapter(body, levels):
    """Gli stili di livello 1 prevalgono; il testo '1. …' copre i file senza stili."""
    children = list(body)
    for i, p in enumerate(children):
        if p.tag == w('p') and text(p) and text(p).casefold() not in ('sommario', 'indice') and heading_level(p, levels) == 1:
            return i
    for i, p in enumerate(children):
        if p.tag == w('p') and re.match(r'^1[.)]\s+\S', text(p)) and len(text(p)) < 240:
            return i
    return None

def toc_ranges(body):
    """Segue i campi annidati per eliminare anche i risultati del vecchio TOC."""
    stack, ranges = [], []
    for i, child in enumerate(body):
        for node in child.iter():
            if node.tag == w('fldSimple') and re.match(r'^\s*TOC\b', node.get(w('instr'), ''), re.I):
                ranges.append((i, i))
            elif node.tag == w('fldChar'):
                kind = node.get(w('fldCharType'))
                if kind == 'begin': stack.append([i, ''])
                elif kind == 'end' and stack:
                    start, code = stack.pop()
                    if re.match(r'^\s*TOC\b', code, re.I): ranges.append((start, i))
            elif node.tag == w('instrText') and stack:
                stack[-1][1] += node.text or ''
    return ranges

def analyze(main, levels):
    body = main.find(w('body'))
    chapter = first_chapter(body, levels)
    ranges = toc_ranges(body)
    stop = min([a for a, _ in ranges] + ([chapter] if chapter is not None else [0]))
    # Il titolo del sommario può trovarsi fuori dal campo: non è copertina.
    prefix = []
    for child in list(body)[:stop]:
        value = text(child)
        if value.casefold() in ('sommario', 'indice'):
            break
        if value: prefix.append(value)
    joined = '\n'.join(prefix)
    recognizable = bool(prefix) and (any(k in joined.upper() for k in ('RELAZIONE', 'FASCICOLO', 'ALLEGATO')) or
        any(prop(p, 'w:pPr/w:pStyle').lower() in ('title', 'titolo') for p in list(body)[:stop]))
    return {'has_cover': recognizable, 'has_intro': bool(prefix), 'cover_text': joined if recognizable else '',
            'has_toc': bool(ranges), 'first_chapter_found': chapter is not None}

def remove_toc(main):
    body = main.find(w('body')); children = list(body); remove = set()
    for start, end in toc_ranges(body):
        remove.update(range(start, end + 1))
        # Rimuove soltanto il titolo immediatamente precedente, non altre introduzioni.
        for j in range(start - 1, -1, -1):
            if not text(children[j]): continue
            if text(children[j]).casefold() in ('sommario', 'indice'): remove.add(j)
            break
    for i in sorted(remove, reverse=True):
        node = children[i]
        # Le proprietà di sezione si trasferiscono a un paragrafo vuoto per non perdere margini e orientamento.
        sections = list(node.iter(w('sectPr')))
        if sections:
            p = el('p'); pp = el('pPr'); pp.append(copy.deepcopy(sections[-1])); p.append(pp)
            body.insert(list(body).index(node), p)
        body.remove(node)

def configure_front(main, levels, options):
    """Restituisce il segnaposto del sommario e lo stato della copertina inserita."""
    initial = analyze(main, levels); body = main.find(w('body'))
    if options.get('add_toc', True):
        remove_toc(main)
        # Writer può esportare le interruzioni su un paragrafo vuoto prima del capitolo.
        # Ricreare il sommario non deve accumulare pagine vuote tra indice e contenuto.
        chapter = first_chapter(body, levels)
        if chapter is not None:
            for child in reversed(list(body)[:chapter]):
                if child.tag != w('p') or text(child) or list(child.iter(w('sectPr'))) or list(child.iter(w('drawing'))) or list(child.iter(w('pict'))): break
                body.remove(child)
    add_cover = bool(options.get('add_cover', False))
    preserve_cover = initial['has_cover'] and options.get('existing_cover', 'preserve') == 'preserve'
    if add_cover and not preserve_cover and not options.get('cover_title', '').strip():
        raise ValueError('Inserire il titolo della copertina oppure disattivare la copertina.')
    if add_cover and initial['has_cover'] and not preserve_cover:
        chapter = first_chapter(body, levels)
        if chapter is None: raise ValueError('La copertina esistente non è separabile dal primo capitolo.')
        # La sostituzione è esplicita e opera solo su una copia del documento.
        for child in list(body)[:chapter]: body.remove(child)
    inserted = add_cover and not preserve_cover
    if inserted:
        section = copy.deepcopy(body.find(w('sectPr')))
        if section is None: section = el('sectPr')
        for tag in ('type', 'vAlign', 'titlePg', 'pgNumType'):
            for old in list(section.findall(w(tag))): section.remove(old)
        section.extend([el('type', val='nextPage'), el('pgNumType', start=1)])
        title = options['cover_title'].strip()
        subtitle = options.get('cover_subtitle', '').strip()
        blocks = [(line, 44) for line in title.splitlines()]
        if subtitle: blocks += [('', 24)] + [(line, 36) for line in subtitle.splitlines()]
        # La spaziatura esplicita funziona sia in Word sia in Writer, che non conserva vAlign.
        page = section.find(w('pgSz')); margin = section.find(w('pgMar'))
        available_height = int(page.get(w('h'), '16838')) if page is not None else 16838
        available_width = int(page.get(w('w'), '11906')) if page is not None else 11906
        if margin is not None:
            available_height -= int(margin.get(w('top'), '1440')) + int(margin.get(w('bottom'), '1440'))
            available_width -= int(margin.get(w('left'), '1440')) + int(margin.get(w('right'), '1440'))
        estimated_height = 0
        for value, size in blocks:
            # Stima prudente delle righe, in twip, per titoli su più righe e formati diversi dall'A4.
            lines = max(1, math.ceil(sum(.3 if ch.isspace() else .65 if ch.isupper() else .5 for ch in value) * size * 10 / available_width))
            estimated_height += lines * size * 12 + 100
        before = max(0, int((available_height - estimated_height) / 2))
        cover = []
        for index, (value, size) in enumerate(blocks):
            p = el('p'); pp = el('pPr')
            pp.extend([el('jc', val='center'), el('spacing', before=before if index == 0 else 0, after=100, line=size * 12, lineRule='atLeast'), el('outlineLvl', val=9), el('keepNext')])
            p.append(pp); run = el('r'); rp = el('rPr')
            rp.extend([el('rFonts', ascii='Arial', hAnsi='Arial', cs='Arial'), el('sz', val=size), el('szCs', val=size), el('b')])
            run.append(rp); t = el('t'); t.text = value; run.append(t); p.append(run); cover.append(p)
        end = el('p'); pp = el('pPr'); pp.append(section); end.append(pp); cover.append(end)
        for i, p in enumerate(cover): body.insert(i, p)
        # La numerazione prosegue dalla copertina anche se il file originale ripartiva da 1.
        for current in list(main.iter(w('sectPr')))[1:]:
            pg = current.find(w('pgNumType'))
            if pg is not None: pg.attrib.pop(w('start'), None)
        insert_at = len(cover)
    else:
        chapter = first_chapter(body, levels)
        insert_at = chapter if chapter is not None else 0
    marker = None
    if options.get('add_toc', True):
        marker = 'TACALCOLOTOC' + uuid.uuid4().hex
        p = el('p'); pp = el('pPr'); pp.append(el('outlineLvl', val=9))
        previous_section = insert_at and list(list(body)[insert_at - 1].iter(w('sectPr')))
        if insert_at and not inserted and not previous_section: pp.append(el('pageBreakBefore'))
        p.append(pp); run = el('r'); t = el('t'); t.text = marker; run.append(t); p.append(run)
        body.insert(insert_at, p)
        # Un'unica interruzione sul contenuto successivo, non sul paragrafo vuoto lasciato dall'indice.
        for content in list(body)[insert_at + 1:]:
            if content.tag == w('p') and text(content):
                cp = content.find(w('pPr'))
                if cp is None: cp = el('pPr'); content.insert(0, cp)
                if cp.find(w('pageBreakBefore')) is None: cp.append(el('pageBreakBefore'))
                break
    return marker, inserted
