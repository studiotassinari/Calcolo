"""Struttura OOXML della copertina, del sommario e dei salti di pagina nel testo."""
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

def sta_table(body):
    """Identifica solo il cartiglio del convertitore, mai una generica tabella di calcolo."""
    if len(body) and body[0].tag == w('tbl'):
        style = prop(body[0], 'w:tblPr/w:tblStyle')
        if re.fullmatch(r'STA[0-9a-f]{10}Grigliatabella', style) and len(body[0].findall(w('tr'))) == 5:
            return body[0]
    return None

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
    table = sta_table(body)
    if table is not None:
        recognizable = True
        joined = '\n'.join(text(cell) for row in table.findall(w('tr'))[2:4] for cell in row.findall(w('tc')))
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

def paginate_body(main, levels, styles, toc_marker=None):
    """Impone l'inizio pagina solo ai titoli di livello 1 e spezza le catene di righe di calcolo."""
    body = main.find(w('body'))
    children = list(body)
    chapter = first_chapter(body, levels)
    # Il sommario e la copertina hanno i loro confini, indipendenti dall'impaginazione dei capitoli.
    # Prima di Writer l'indice è un segnaposto. Dopo l'esportazione è un campo TOC.
    start = max((b + 1 for _, b in toc_ranges(body) if chapter is None or b < chapter), default=0)
    if toc_marker:
        start = next((i + 1 for i, p in enumerate(children) if text(p) == toc_marker), start)
    if not start and chapter is not None and analyze(main, levels)['has_cover']:
        start = chapter
    # In assenza di Titolo 1, non togliere il salto che separa l'indice dal primo testo.
    if start and (chapter is None or heading_level(children[chapter], levels) != 1):
        start = next((i + 1 for i in range(start, len(children)) if text(children[i])), start)
    # Vincoli eventualmente ereditati dallo stile: disattivarli sul singolo paragrafo, senza alterare gli stili del sommario.
    flags = ('keepNext', 'keepLines', 'pageBreakBefore')
    by_id = {s.get(w('styleId')): s for s in styles.findall(w('style')) if s.get(w('type')) == 'paragraph'}
    default = next((key for key, style in by_id.items() if style.get(w('default')) in ('1', 'true', 'on')), 'Normal')
    inherited = {}
    def on(node):
        return node is not None and node.get(w('val'), '1').lower() not in ('0', 'false', 'off')
    def style_flags(sid):
        if sid not in inherited:
            enabled, seen = {}, set()
            while sid in by_id and sid not in seen:
                seen.add(sid)
                style = by_id[sid]
                for key in flags:
                    value = style.find('w:pPr/w:' + key, NS)
                    if key not in enabled and value is not None:
                        enabled[key] = on(value)
                sid = prop(style, 'w:basedOn')
            for key in flags:
                if key not in enabled:
                    enabled[key] = on(styles.find('w:docDefaults/w:pPrDefault/w:pPr/w:' + key, NS))
            return enabled
        return inherited[sid]
    count, discard = 0, set()
    for p in children[start:]:
        if p.tag != w('p'):
            continue
        # Writer può esportare un salto come paragrafo vuoto col solo w:br, anche con stile Titolo 4 o 5.
        # Non eliminare le normali interruzioni di riga, i segnalibri, le figure o le proprietà di sezione.
        had_break = False
        for run in p.iter(w('r')):
            for br in list(run.findall(w('br'))):
                if br.get(w('type')) == 'page':
                    run.remove(br)
                    had_break = True
            for cached in list(run.findall(w('lastRenderedPageBreak'))):
                run.remove(cached)
        if had_break and not text(p) and all(c.tag == w('pPr') or c.tag == w('r') and
                all(x.tag in (w('rPr'), w('t')) for x in c) for c in p) and p.find('w:pPr/w:sectPr', NS) is None:
            discard.add(p)
            continue
        level = heading_level(p, levels)
        title = level == 1 and bool(text(p)) and text(p).casefold() not in ('sommario', 'indice')
        count += int(title)
        sid = prop(p, 'w:pPr/w:pStyle', default)
        if sid not in inherited:
            inherited[sid] = style_flags(sid)
        pp = p.find(w('pPr'))
        for index, key in enumerate(flags):
            # Un titolo può restare con la prima riga del suo testo, senza vincolare tutte le righe della tabella.
            if level and key != 'pageBreakBefore':
                continue
            desired = title and key == 'pageBreakBefore'
            current = None if pp is None else pp.find(w(key))
            if current is None and not desired and not inherited[sid][key]:
                continue
            if pp is None:
                pp = el('pPr')
                p.insert(0, pp)
            if current is not None:
                pp.remove(current)
            if desired or inherited[sid][key]:
                # L'ordine di pPr è definito dallo schema WordprocessingML.
                after = {w('pStyle'), *(w(k) for k in flags[:index])}
                pos = next((j for j, child in enumerate(pp) if child.tag not in after), len(pp))
                pp.insert(pos, el(key, val=int(desired)))
    if discard:
        body[:] = [node for node in children if node not in discard]
    return count
