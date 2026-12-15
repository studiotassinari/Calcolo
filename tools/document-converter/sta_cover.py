"""Inserisce la prima sezione del DOTX TA senza modificare gli stili del documento convertito."""
import copy
import uuid
import xml.etree.ElementTree as ET
from document_structure import w, el, text

R = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'
REL = 'http://schemas.openxmlformats.org/package/2006/relationships'
CT = 'http://schemas.openxmlformats.org/package/2006/content-types'
WP = 'http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing'


def _fill(cell, value):
    """Il modello divide alcuni segnaposto in più run: mantiene formati e proprietà di cella."""
    runs = list(cell.iter(w('t')))
    if not runs:
        raise ValueError('Segnaposto del cartiglio TA mancante.')
    runs[0].text = value
    for run in runs[1:]:
        run.text = ''


def _styles(package, template, parts, prefix):
    """Copia solo gli stili usati dal frontespizio, con identificatori e nomi propri."""
    # In assenza della famiglia del modello, Writer può ripiegare su un carattere decorativo.
    if 'word/fontTable.xml' in package.files:
        fonts = package.xml('word/fontTable.xml')
        existing = {font.get(w('name')) for font in fonts}
        for font in template.xml('word/fontTable.xml'):
            if font.get(w('name')) == 'Arial Nova Cond' and font.get(w('name')) not in existing:
                fonts.append(copy.deepcopy(font))
    styles = package.xml('word/styles.xml')
    source = template.xml('word/styles.xml')
    refs = {w('pStyle'), w('rStyle'), w('tblStyle'), w('basedOn')}
    used = set()
    for part in parts:
        for para in part.iter(w('p')):
            pp = para.find(w('pPr'))
            if pp is None:
                pp = el('pPr')
                para.insert(0, pp)
            if pp.find(w('pStyle')) is None:
                pp.insert(0, el('pStyle', val='Normale'))
        for node in part.iter():
            if node.tag in refs:
                name = node.get(w('val'))
                used.add(name)
                node.set(w('val'), prefix + name)
    available = {s.get(w('styleId')): s for s in source.findall(w('style'))}
    copied = set()
    while used:
        name = used.pop()
        if name in copied:
            continue
        style = copy.deepcopy(available[name])
        copied.add(name)
        style.attrib.pop(w('default'), None)
        style.set(w('styleId'), prefix + name)
        style.find(w('name')).set(w('val'), prefix + name)
        for link in list(style.findall(w('link'))):
            style.remove(link)
        base = style.find(w('basedOn'))
        if base is not None:
            parent = base.get(w('val'))
            used.add(parent)
            base.set(w('val'), prefix + parent)
        # I valori predefiniti del modello non devono dipendere dal font del file RTF.
        if name == 'Normale':
            rp = style.find(w('rPr'))
            defaults = source.find(w('docDefaults') + '/' + w('rPrDefault') + '/' + w('rPr'))
            for tag in ('sz', 'szCs'):
                if rp.find(w(tag)) is None:
                    rp.append(copy.deepcopy(defaults.find(w(tag))))
        styles.append(style)


def insert(package, template, values, marker, filename):
    """Sostituisce solo il segnaposto dopo l'impaginazione, così il motore non appiattisce la griglia né rimuove il logo."""
    body = package.xml('word/document.xml').find(w('body'))
    if text(body[0]) != marker:
        raise ValueError('Pagina riservata al cartiglio STA non individuata.')
    end = next((i for i, p in enumerate(list(body)[:2]) if p.find('.//' + w('sectPr')) is not None), None)
    if end is None or end and text(body[end]):
        raise ValueError('Prima pagina STA non separabile dal resto del documento.')
    sections = list(body.iter(w('sectPr')))
    if len(sections) < 2:
        raise ValueError('Sezione successiva al cartiglio STA non trovata.')
    original = template.xml('word/document.xml').find(w('body'))
    page = []
    for node in original:
        page.append(copy.deepcopy(node))
        if node.find('.//' + w('sectPr')) is not None:
            break
    section = page[-1].find('.//' + w('sectPr'))
    table = page[0]
    rows = table.findall(w('tr'))
    # Le colonne 2 e 3 del DOTX sono unite per la descrizione. Separarle
    # nelle due righe delle revisioni senza modificare la griglia del resto del cartiglio.
    widths = [col.get(w('w')) for col in table.find(w('tblGrid')).findall(w('gridCol'))]
    for row in rows[:2]:
        issue = row.findall(w('tc'))[1]
        revision = copy.deepcopy(issue)
        for cell, width in zip((revision, issue), widths[1:3], strict=True):
            props = cell.find(w('tcPr'))
            props.remove(props.find(w('gridSpan')))
            props.find(w('tcW')).set(w('w'), width)
        row.insert(list(row).index(issue), revision)
    values = {'revision': '00', **values}
    for index, keys in enumerate((('date', 'revision', 'issue', 'author', 'checker', 'approver'),
                                  ('discipline', 'document', 'subject'), ('job', 'project', 'client')), 1):
        for cell, key in zip(rows[index].findall(w('tc')), keys, strict=True):
            _fill(cell, values[key])
    header = copy.deepcopy(template.xml('word/header1.xml'))
    footer = copy.deepcopy(template.xml('word/footer1.xml'))
    for cell, key in zip(header.iter(w('tc')), ('job', 'client', 'project', 'document'), strict=True):
        _fill(cell, text(cell) + ' ' + values[key])
    # Conserva i campi Word FILENAME e PAGE. La cache non deve mostrare il nome temporaneo.
    _fill(footer.find('.//' + w('fldSimple')), filename.upper())
    prefix = 'STA' + uuid.uuid4().hex[:10]
    _styles(package, template, page + [header, footer], prefix)
    types = package.xml('[Content_Types].xml')
    rels = package.xml('word/_rels/document.xml.rels')

    def relate(kind, target, external=False):
        rid = 'rId' + uuid.uuid4().hex
        ref = ET.SubElement(rels, '{' + REL + '}Relationship', Id=rid, Type=R + '/' + kind, Target=target)
        if external:
            ref.set('TargetMode', 'External')
        return rid

    def add_part(kind, name, content, mime):
        part = 'word/' + name
        if isinstance(content, bytes):
            package.files[part] = content
        else:
            package.putxml(part, content)
        ET.SubElement(types, '{' + CT + '}Override', PartName='/' + part, ContentType=mime)
        return relate(kind, name)

    # La parte della relazione che segue il frontespizio mantiene i propri riferimenti, anche se ereditati.
    for kind, part in (('header', header), ('footer', footer)):
        tag = w(kind + 'Reference')
        mime = 'application/vnd.openxmlformats-officedocument.wordprocessingml.' + kind + '+xml'
        rid = add_part(kind, kind + prefix + '.xml', part, mime)
        section.find(tag).set('{' + R + '}id', rid)
        present = {ref.get(w('type')) for ref in sections[1].findall(tag)}
        for ref in sections[0].findall(tag):
            key = ref.get(w('type'))
            if key not in present:
                sections[1].insert(0, copy.deepcopy(ref))
                present.add(key)
        if 'default' not in present:
            empty = el('hdr' if kind == 'header' else 'ftr')
            empty.append(el('p'))
            blank = add_part(kind, kind + prefix + 'Empty.xml', empty, mime)
            ref = el(kind + 'Reference', type='default')
            ref.set('{' + R + '}id', blank)
            sections[1].insert(0, ref)
    links = {e.get('Id'): e for e in template.xml('word/_rels/document.xml.rels')}
    for node in table.iter():
        for key in ('{' + R + '}embed', '{' + R + '}id'):
            if key not in node.attrib:
                continue
            link = links[node.get(key)]
            if link.get('Type') == R + '/image':
                rid = add_part('image', 'media/' + prefix + '.jpeg', template.files['word/' + link.get('Target')], 'image/jpeg')
            elif link.get('Type') == R + '/hyperlink':
                rid = relate('hyperlink', link.get('Target'), True)
            else:
                raise ValueError('Risorsa del modello TA non prevista.')
            node.set(key, rid)
    # Identificatore univoco anche nei documenti in cui le figure originali vengono conservate.
    drawing = '{' + WP + '}docPr'
    last = max((int(i.get('id', 0)) for i in body.iter(drawing)), default=0)
    for index, node in enumerate(table.iter(drawing), 1):
        node.set('id', str(last + index))
    body[:end + 1] = page
