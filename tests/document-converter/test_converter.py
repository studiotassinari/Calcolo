"""Regressioni documentali: perdita di dati, falsi positivi e duplicazione delle pagine iniziali."""
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'tools/document-converter'))
import convert_document as engine
import document_structure as structure

W = engine.W
def p(value='', style=None):
    node = engine.element('p')
    if style:
        pp = engine.element('pPr'); pp.append(engine.element('pStyle', val=style)); node.append(pp)
    r = engine.element('r'); t = engine.element('t'); t.text = value; r.append(t); node.append(r)
    return node
def document(*nodes):
    root = engine.element('document'); body = engine.element('body'); root.append(body); body.extend(nodes)
    sect = engine.element('sectPr'); sect.append(engine.element('pgSz', w=11906, h=16838)); sect.append(engine.element('pgMar', left=800, right=800))
    body.append(sect); return root
def toc():
    nodes = [p('Sommario', 'TOCHeading'), p()]
    run = engine.element('r'); run.append(engine.element('fldChar', fldCharType='begin')); code = engine.element('instrText'); code.text = ' TOC \\o "1-3" '; run.append(code); run.append(engine.element('fldChar', fldCharType='separate')); nodes[-1].append(run)
    nodes.append(p('Vecchia voce 99', 'TOC1'))
    nested = engine.element('r'); nested.extend([engine.element('fldChar', fldCharType='begin'), engine.element('fldChar', fldCharType='end')]); nodes[-1].append(nested)
    nodes.append(p()); run = engine.element('r'); run.append(engine.element('fldChar', fldCharType='end')); nodes[-1].append(run)
    return nodes
class Package:
    def __init__(self, main):
        self.files = {'word/document.xml': b'', 'word/styles.xml': b''}
        self.roots = {'word/document.xml': main, 'word/styles.xml': engine.element('styles')}
    def xml(self, name): return self.roots[name]
    def putxml(self, name, root): self.roots[name] = root

class ConverterTests(unittest.TestCase):
    def test_simple_footer_fields_do_not_duplicate_cached_numbers(self):
        root = engine.element('ftr'); para = p('Pagina '); root.append(para)
        field = engine.element('fldSimple', instr=' PAGE '); field.append(p('12')[0]); para.append(field)
        self.assertEqual(engine.footer_plain(root), 'Pagina {pagina}')

    def test_explicit_body_outline_does_not_inherit_heading_one(self):
        package = Package(document(p('1. Verifiche', 'H1')))
        styles = package.xml('word/styles.xml')
        for sid, based, level in [('H1', None, 0), ('TOCHeading', 'H1', 9)]:
            s = engine.element('style', styleId=sid); pp = engine.element('pPr'); pp.append(engine.element('outlineLvl', val=level)); s.append(pp)
            if based: s.append(engine.element('basedOn', val=based))
            styles.append(s)
        levels = engine.style_levels(package)
        self.assertEqual(levels['H1'], 1); self.assertIsNone(levels['TOCHeading'])

    def test_regeneration_drops_only_empty_breaks_at_toc_boundary(self):
        empty = p(); r = engine.element('r'); r.extend([engine.element('br', type='page'), engine.element('br', type='page')]); empty.append(r)
        main = document(p('RELAZIONE DI PROVA'), *toc(), empty, p('1. Verifiche', 'H1'))
        structure.configure_front(main, {'H1': 1}, {'add_cover': True, 'existing_cover': 'preserve'})
        self.assertFalse(list(main.iter(engine.w('br'))))

    def test_document_starting_with_chapter_gets_cover_before_toc(self):
        main = document(p('1. Verifiche', 'H1'), p('Testo tecnico'))
        marker, inserted = structure.configure_front(main, {'H1': 1}, {'add_cover': True, 'cover_title': 'Opera di prova', 'cover_subtitle': 'Fascicolo dei calcoli'})
        contents = [structure.text(x) for x in main.find(engine.w('body'))]
        self.assertTrue(inserted); self.assertLess(contents.index('Opera di prova'), contents.index(marker)); self.assertLess(contents.index(marker), contents.index('1. Verifiche'))
        self.assertEqual(len(list(main.iter(engine.w('sectPr')))), 2)
        self.assertNotIn('heading1', ET.tostring(main, encoding='unicode').lower())

    def test_existing_toc_replaced_without_old_result_or_field_residue(self):
        main = document(p('RELAZIONE DI PROVA'), *toc(), p('1. Verifiche', 'H1'))
        self.assertTrue(structure.analyze(main, {'H1': 1})['has_toc'])
        marker, inserted = structure.configure_front(main, {'H1': 1}, {'add_cover': True, 'existing_cover': 'preserve'})
        self.assertFalse(inserted); self.assertNotIn('Vecchia voce', structure.text(main)); self.assertEqual(len(list(main.iter(engine.w('fldChar')))), 0)
        values = [structure.text(x) for x in main.find(engine.w('body'))]
        self.assertEqual(values[:3], ['RELAZIONE DI PROVA', marker, '1. Verifiche'])

    def test_existing_cover_replaced_only_when_explicit(self):
        main = document(p('RELAZIONE VECCHIA'), p('Corpo D'), *toc(), p('1. Verifiche', 'H1'), p('Dati da conservare'))
        structure.configure_front(main, {'H1': 1}, {'add_cover': True, 'cover_title': 'Opera nuova', 'existing_cover': 'replace'})
        value = structure.text(main)
        self.assertNotIn('VECCHIA', value); self.assertNotIn('Corpo D', value); self.assertIn('Dati da conservare', value); self.assertIn('Opera nuova', value)

    def test_disabling_cover_and_toc_preserves_intro(self):
        main = document(p('Introduzione da conservare'), *toc(), p('1. Verifiche', 'H1'))
        before = ET.tostring(main)
        self.assertEqual(structure.configure_front(main, {'H1': 1}, {'add_cover': False, 'add_toc': False}), (None, False))
        self.assertEqual(before, ET.tostring(main))

    def test_plain_numbered_first_chapter_is_found(self):
        main = document(p('1. Verifiche'), p('Dati'))
        self.assertTrue(structure.analyze(main, {})['first_chapter_found'])
        self.assertFalse(structure.analyze(main, {})['has_cover'])

    def test_cover_requires_title(self):
        with self.assertRaises(ValueError): structure.configure_front(document(p('1. Verifiche')), {}, {'add_cover': True})

    def test_removal_preserves_technical_headings_centered_text_and_cells(self):
        picture = p(); r = engine.element('r'); r.append(engine.element('drawing')); picture.append(r)
        table = engine.element('tbl'); row = engine.element('tr'); cell = engine.element('tc'); cell.append(p('Geometria')); row.append(cell); table.append(row)
        centered = p('Descrizione tecnica importante'); pp = engine.element('pPr'); pp.append(engine.element('jc', val='center')); centered.insert(0, pp)
        main = document(p('Geometria'), p('Geometria delle campate', 'H3'), p('Diagramma verifica stato limite ultimo taglio'), centered, picture, p('Figura successiva', 'Caption'), table)
        images, labels = engine.remove_images(Package(main))
        self.assertEqual((images, labels), (1, 3))
        self.assertIn('Geometria delle campate', structure.text(main)); self.assertIn('Descrizione tecnica importante', structure.text(main)); self.assertEqual(structure.text(cell), 'Geometria')

    def test_flattening_retains_multiline_numbers_and_unicode(self):
        table = engine.element('tbl')
        for values in [('Parametro', 'Valore'), ('α β', '12,345\n-0.007'), ('Descrizione estesa della verifica per la campata', '123456789')]:
            row = engine.element('tr')
            for value in values:
                cell = engine.element('tc')
                for line in value.split('\n'): cell.append(p(line))
                row.append(cell)
            table.append(row)
        main = document(table); package = Package(main)
        count, cells, wrapped = engine.flatten_tables(package)
        self.assertEqual((count, cells), (1, 6)); self.assertEqual(len(list(main.iter(engine.w('tbl')))), 0)
        value = structure.text(main)
        for expected in ('α β', '12,345', '-0.007', '123456789'): self.assertIn(expected, value)
        styles = ET.tostring(package.xml('word/styles.xml'), encoding='unicode')
        self.assertIn('Courier New', styles); self.assertIn('val="11"', styles)
        lines = [engine.text_of(x) for x in main.find(engine.w('body')) if x.tag == engine.w('p')]
        self.assertEqual(len({line.index('|') for line in lines if '|' in line}), 1)
        self.assertEqual(sum(set(line)=={'-'} for line in lines), 3)

    def test_spacing_compatibility_is_removed_including_explicit_false(self):
        package = Package(document())
        settings = engine.element('settings'); compat = engine.element('compat'); settings.append(compat)
        compat.extend([engine.element('balanceSingleByteDoubleByteWidth', val=0), engine.element('doNotExpandShiftReturn')])
        package.files['word/settings.xml'] = b''; package.roots['word/settings.xml'] = settings
        engine.flatten_tables(package)
        self.assertIsNone(compat.find(engine.w('balanceSingleByteDoubleByteWidth')))
        self.assertIsNotNone(compat.find(engine.w('doNotExpandShiftReturn')))

    def test_rules_enclose_multiline_header_without_swallowing_wrapped_data(self):
        rows = [{'header': header, 'cells': [{'text': a, 'align': 'left'}, {'text': b, 'align': 'right'}]} for header,a,b in
                [(True,'Gruppo','Misura'),(True,'Nome lungo','Unita'),(False,'Dato esteso da mandare a capo','-123.45')]]
        record = {'rows': rows}
        encoded = engine.rtf_tables.format_table(record, 20, allow_body_wrap=True)
        lines, spans = record['lines'], record['spans']
        self.assertEqual([i for i,line in enumerate(lines) if set(line)=={'-'}], [0,record['header_lines']+1,len(lines)-1])
        self.assertEqual([row['header'] for row in rows], [True,True,False])
        self.assertIn(rb'\fs11', encoded)
        for row,(start,end) in zip(rows,spans):
            offset=0
            for cell,width in zip(row['cells'],record['widths']):
                rebuilt=''.join(line[offset:offset+width].strip() for line in lines[start:end])
                self.assertEqual(''.join(rebuilt.split()), ''.join(cell['text'].split()))
                offset+=width+len(record['delimiter'])

    def test_first_logical_row_is_header_when_no_header_flag(self):
        record={'rows':[{'header':False,'cells':[{'text':v,'align':'left'}]} for v in ['Titolo\nsu due righe','Dato']]}
        engine.rtf_tables.format_table(record)
        self.assertEqual(record['header_lines'],2)
        self.assertEqual([i for i,line in enumerate(record['lines']) if set(line)=={'-'}],[0,3,5])

if __name__ == '__main__': unittest.main()
