"""Regressione visiva: misura le coordinate dei separatori nel PDF del DOCX definitivo."""
from pathlib import Path
import copy
import json
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/document-converter'))
import convert_document as converter

def run(engine,directory,seed_docx):
    import pdfplumber
    directory.mkdir(parents=True,exist_ok=True)
    values=[(True,('x','Forza','Esito')),(True,('m','kN','')),
            (False,('0','1','Si')),(False,('0.15','-123.45','No')),
            (False,('10.02','0.000935','Si')),(False,('9.87','','N/D'))]
    record={'rows':[{'header':header,'cells':[{'text':value,'align':'left'} for value in row]} for header,row in values]}
    converter.rtf_tables.format_table(record)
    expected=record['lines']
    package=converter.Package(seed_docx)
    body=package.xml('word/document.xml').find(converter.w('body'))
    section=copy.deepcopy(body.find(converter.w('sectPr')))
    for node in list(body): body.remove(node)
    table=converter.element('tbl')
    for header,row in values:
        tr=converter.element('tr')
        if header:
            pp=converter.element('trPr'); pp.append(converter.element('tblHeader')); tr.append(pp)
        for value in row:
            cell=converter.element('tc'); cell.append(converter.text_paragraph(value,'Normal')); tr.append(cell)
        table.append(tr)
    body.extend([table,section])
    settings=package.xml('word/settings.xml'); compat=settings.find(converter.w('compat'))
    if compat is None: compat=converter.element('compat'); settings.append(compat)
    compat.append(converter.element('balanceSingleByteDoubleByteWidth'))
    source_docx=directory/'spazi-compressi.docx'; package.write(source_docx)

    # RTF sintetico nel formato del percorso rapido, senza dati o file dell'utente.
    rtf=r'{\rtf1\ansi\deff0{\fonttbl{\f0 Arial;}{\f2\fnil\fcharset0 Courier New;}}\paperw11906\paperh16838\margl1000\margr1000'
    for header,row in values:
        properties=r'\trowd'+(r'\trhdr' if header else '')+r'\cellx2000\cellx4000\cellx6000'
        rtf+='{'+properties+'}\r\n{\\intbl'+''.join('{\\ql '+value+r'\cell}' for value in row)+'}\r\n{'+properties+r'\row}'
    rtf+='}'
    source_rtf=directory/'rapido.rtf'; source_rtf.write_text(rtf,encoding='ascii',newline='')
    for kind,source in [('docx',source_docx),('rtf',source_rtf)]:
        workspace=directory/kind; workspace.mkdir(exist_ok=True)
        def execute(job):
            path=workspace/'job.json'; result=workspace/'result.json'
            job.update(input=str(source),workspace=str(workspace),engine=str(engine),result=str(result))
            path.write_text(json.dumps(job),encoding='utf8')
            subprocess.run([str(engine/'program/python.exe'),str(ROOT/'tools/document-converter/convert_document.py'),str(path)],check=True,timeout=180)
            return json.loads(result.read_text(encoding='utf8'))
        info=execute({'action':'inspect'})
        assert info['fast_tables']==(1 if kind=='rtf' else 0)
        output=workspace/'risultato.docx'; pdf=output.with_suffix('.pdf')
        execute(dict(action='convert',prepared=info['prepared'],fast_tables=info['fast_tables'],output=str(output),qa_pdf=str(pdf),
                     options=dict(add_cover=False,add_toc=False,remove_images=False,heading_page_break=False,left='',center='',right='')))
        with pdfplumber.open(pdf) as doc:
            assert len(doc.pages)==1
            chars=doc.pages[0].chars
            assert all('CourierNew' in c['fontname'] and abs(c['size']-5.5)<.001 for c in chars)
            rows={}
            for char in chars: rows.setdefault(round(char['top'],3),[]).append(char)
            assert len(rows)==len(expected)
            reference=None; rules=0
            for expected_line,line in zip(expected,rows.values()):
                assert ''.join(c['text'] for c in line).rstrip()==expected_line.rstrip()
                pipes=[round(c['x0'],3) for c in line if c['text']=='|']
                if pipes:
                    if reference is None: reference=pipes
                    assert pipes==reference, (kind,reference,pipes)
                else:
                    assert set(expected_line)=={'-'}; rules+=1
            assert rules==3
        print('PASS rendering '+kind+': Courier New 5,5, coordinate delle colonne, intestazione multipla e tre righe di trattini',flush=True)
