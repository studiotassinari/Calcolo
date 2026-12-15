"""Conversione locale degli allegati: Word non viene avviato e non ci sono richieste di rete."""
from pathlib import Path
import os, sys, json, re, zipfile, time, uuid, subprocess, traceback, io, copy, tempfile, shutil
import xml.etree.ElementTree as ET
from collections import Counter
import rtf_tables
import document_structure
import sta_cover

W='http://schemas.openxmlformats.org/wordprocessingml/2006/main'
R='http://schemas.openxmlformats.org/officeDocument/2006/relationships'
REL='http://schemas.openxmlformats.org/package/2006/relationships'
CT='http://schemas.openxmlformats.org/package/2006/content-types'
XML='http://www.w3.org/XML/1998/namespace'
NS={'w':W,'r':R}
for prefix,uri in NS.items(): ET.register_namespace(prefix,uri)
def w(tag): return '{'+W+'}'+tag
def attr(node,key,default=None): return node.get(w(key),default) if node is not None else default
def element(tag,**attrs): return ET.Element(w(tag),{w(k):str(v) for k,v in attrs.items()})
def text_of(node):
    if node is None: return ''
    return ''.join(n.text or '' if n.tag==w('t') else '\t' if n.tag==w('tab') else '\n' if n.tag in (w('br'),w('cr')) else '' for n in node.iter())
def progress(value,message): print(json.dumps({'progress':value,'message':message},ensure_ascii=False),flush=True)

class Package:
    def __init__(self,path):
        with zipfile.ZipFile(path) as z:
            self.files={n.replace('\\','/'):z.read(n) for n in z.namelist()}
        self.roots={}; self.namespaces={}
    def xml(self,name):
        if name not in self.roots:
            raw=self.files[name]
            decls=dict(v for event,v in ET.iterparse(io.BytesIO(raw),events=['start-ns']))
            self.namespaces[name]=decls
            self.roots[name]=ET.fromstring(raw)
        return self.roots[name]
    def putxml(self,name,root): self.roots[name]=root
    def write(self,path):
        for name,root in self.roots.items():
            decls=self.namespaces.get(name,{})
            for prefix,uri in decls.items():
                try: ET.register_namespace(prefix,uri)
                except ValueError: pass
            raw=ET.tostring(root,encoding='utf-8',xml_declaration=True)
            # Conserva i namespace citati da mc:Ignorable e da attributi con nomi qualificati.
            for prefix,uri in decls.items():
                key=('xmlns:'+prefix) if prefix else 'xmlns'
                if (key+'=').encode() not in raw:
                    root.set(key,uri)
            self.files[name]=ET.tostring(root,encoding='utf-8',xml_declaration=True)
        with zipfile.ZipFile(path,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
            for name,data in self.files.items(): z.writestr(name,data)

class Office:
    def __init__(self,engine,workspace):
        import uno
        self.uno=uno; self.process=None; self.doc=None
        # Un percorso breve evita i limiti Windows nei file interni del profilo Writer.
        self.profile=Path(tempfile.mkdtemp(prefix='TA-Documenti-')).resolve()
        profile=self.profile
        pipe='alleggerisci_'+uuid.uuid4().hex
        log=(workspace/'office.log').open('ab')
        self.process=subprocess.Popen([str(engine/'program/soffice.com'),'-env:UserInstallation='+profile.as_uri(),'--headless','--norestore','--nodefault','--nofirststartwizard','--accept=pipe,name='+pipe+';urp;StarOffice.ComponentContext'],stdout=log,stderr=log,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        log.close()
        local=uno.getComponentContext()
        resolver=local.ServiceManager.createInstanceWithContext('com.sun.star.bridge.UnoUrlResolver',local)
        deadline=time.monotonic()+45
        while True:
            try:
                self.context=resolver.resolve('uno:pipe,name='+pipe+';urp;StarOffice.ComponentContext'); break
            except Exception:
                if self.process.poll() is not None:
                    code=self.process.returncode
                    self.finish()
                    raise RuntimeError('Il motore documenti si è chiuso all’avvio (codice '+str(code)+'). Controllare office.log.')
                if time.monotonic()>deadline:
                    # Nessun processo privato deve restare attivo se la connessione UNO fallisce.
                    self.process.terminate()
                    self.process.wait(timeout=10)
                    self.finish()
                    raise RuntimeError('Il motore di conversione non si è avviato. Controllare office.log.')
                time.sleep(.2)
        self.desktop=self.context.ServiceManager.createInstanceWithContext('com.sun.star.frame.Desktop',self.context)
    def props(self,**values):
        result=[]
        for name,value in values.items():
            p=self.uno.createUnoStruct('com.sun.star.beans.PropertyValue'); p.Name=name; p.Value=value; result.append(p)
        return tuple(result)
    def load(self,path):
        self.doc=self.desktop.loadComponentFromURL(path.resolve().as_uri(),'_blank',0,self.props(Hidden=True,ReadOnly=False,UpdateDocMode=self.uno.getConstantByName('com.sun.star.document.UpdateDocMode.NO_UPDATE'),MacroExecutionMode=self.uno.getConstantByName('com.sun.star.document.MacroExecMode.NEVER_EXECUTE')))
        if self.doc is None: raise RuntimeError('Impossibile leggere il documento selezionato.')
        return self.doc
    def save(self,path,pdf=False):
        self.doc.storeToURL(path.resolve().as_uri(),self.props(FilterName='writer_pdf_Export' if pdf else 'Office Open XML Text',Overwrite=True))
    def finish(self):
        try:
            if self.doc is not None: self.doc.close(True)
            self.desktop.terminate()
        except Exception: pass
        if self.process is not None:
            try: self.process.wait(timeout=10)
            except subprocess.TimeoutExpired: self.process.terminate()
        shutil.rmtree(self.profile,ignore_errors=True)

def style_levels(package):
    styles=package.xml('word/styles.xml')
    records={attr(s,'styleId'):s for s in styles.findall(w('style'))}
    cache={}
    def resolve(sid,seen=None):
        if sid in cache: return cache[sid]
        seen=seen or set()
        if sid in seen or sid not in records: return None
        seen.add(sid); s=records[sid]
        outline=s.find('w:pPr/w:outlineLvl',NS)
        # Il livello 9 significa corpo del testo e interrompe l'ereditarietà (anche per TOC Heading).
        if outline is not None and int(attr(outline,'val'))>=9:
            cache[sid]=None; return None
        level=int(attr(outline,'val'))+1 if outline is not None and int(attr(outline,'val'))<9 else None
        if level is None:
            name=attr(s.find(w('name')),'val','')
            match=re.fullmatch(r'(?:Heading|Titolo)\s*([1-9])(?:\s*\(user\))?',name,re.I)
            if match: level=int(match[1])
        if level is None: level=resolve(attr(s.find(w('basedOn')),'val',''),seen)
        cache[sid]=level
        if level:
            pp=s.find(w('pPr'))
            if pp is None: pp=element('pPr'); s.append(pp)
            if pp.find(w('outlineLvl')) is None: pp.append(element('outlineLvl',val=level-1))
        return level
    for sid in records: resolve(sid)
    return cache

def level_of(p,levels):
    direct=p.find('w:pPr/w:outlineLvl',NS)
    if direct is not None:
        val=int(attr(direct,'val','9')); return val+1 if val<9 else None
    return levels.get(attr(p.find('w:pPr/w:pStyle',NS),'val',''))

def footer_plain(root):
    result=[]
    # Espone segnaposto modificabili e conserva i campi dinamici, ignorando i valori memorizzati.
    def field_nodes(node):
        yield node
        # Le tabulazioni di pPr sono posizioni dei tabulatori, non caratteri del testo.
        if node.tag not in (w('fldSimple'), w('pPr')):
            for child in node: yield from field_nodes(child)
    for p in root.iter(w('p')):
        chunks=[]; field=None; showing=False
        for n in field_nodes(p):
            if n.tag==w('fldChar'):
                kind=attr(n,'fldCharType')
                if kind=='begin': field=''; showing=False
                elif kind=='separate':
                    code=(field or '').strip().upper()
                    chunks.append('{pagine}' if code.startswith('NUMPAGES') else '{pagina}' if code.startswith('PAGE') else '{file}' if code.startswith('FILENAME') else '')
                    showing=True
                elif kind=='end': field=None; showing=False
            elif n.tag==w('instrText') and field is not None: field+=n.text or ''
            elif n.tag==w('t') and field is None and not showing: chunks.append(n.text or '')
            elif n.tag==w('tab') and field is None: chunks.append('\t')
            elif n.tag==w('br') and field is None: chunks.append('\n')
            elif n.tag==w('fldSimple'):
                code=attr(n,'instr','').strip().upper()
                chunks.append('{pagine}' if code.startswith('NUMPAGES') else '{pagina}' if code.startswith('PAGE') else '{file}' if code.startswith('FILENAME') else '')
        # Una tabulazione iniziale indica la colonna destra: strip() la perdeva e duplicava PAGE a sinistra.
        line=''.join(chunks).strip(' \r\n')
        if line.strip():
            result.append('\t'+line if line.startswith('{pagina}') and '\t' not in line else line)
    return '\n'.join(s for s in result if s)

def inspect_docx(path):
    pack=Package(path); main=pack.xml('word/document.xml'); levels=style_levels(pack)
    rels={n.get('Id'):n.get('Target') for n in pack.xml('word/_rels/document.xml.rels')}
    footers=[]; seen=set()
    for sect in main.iter(w('sectPr')):
        for ref in sect.findall(w('footerReference')):
            target=rels.get(ref.get('{'+R+'}id'),'')
            part='word/'+target.lstrip('/') if not target.startswith('/word/') else target[1:]
            part=str(Path(part)).replace('\\','/')
            if part in pack.files and (part,attr(ref,'type')) not in seen:
                seen.add((part,attr(ref,'type'))); footers.append({'kind':attr(ref,'type'),'text':footer_plain(pack.xml(part))})
    primary=next((f['text'] for f in footers if f['kind']=='default' and f['text']),next((f['text'] for f in footers if f['text']),''))
    cols=primary.split('\t')
    left=cols[0] if cols else ''; center=cols[1] if len(cols)>2 else ''; right=cols[-1] if len(cols)>1 else '{pagina}'
    return {'left':left,'center':center,'right':right,'font_size':7,'footers':footers,'tables':sum(1 for _ in main.iter(w('tbl'))),'pictures':sum(1 for p in main.iter(w('p')) if any(n.tag in (w('drawing'),w('pict')) for n in p.iter())),'heading1':sum(level_of(p,levels)==1 for p in main.iter(w('p'))), **document_structure.analyze(main, levels)}

def protect_rtf_images(data):
    """Protegge i byte delle figure RTF con ancore univoche: alcuni generatori riutilizzano gli identificativi."""
    records=[]; pieces=[]; last=0
    for m in re.finditer(rb'\{\\pict\b',data):
        depth=0; end=None
        for t in re.finditer(rb'\\[{}\\]|[{}]',data[m.start():]):
            if t[0]==b'{': depth+=1
            elif t[0]==b'}':
                depth-=1
                if depth==0: end=m.start()+t.end(); break
        if end is None: raise ValueError('Immagine RTF incompleta.')
        raw=data[m.start():end]
        match=re.search(rb'[\r\n]([0-9a-fA-F\s]{40,})\}$',raw)
        ext='jpeg' if b'\\jpegblip' in raw else 'png' if b'\\pngblip' in raw else 'wmf' if b'\\wmetafile' in raw else 'emf' if b'\\emfblip' in raw else None
        if match is None or ext is None or b'\\bin' in raw: continue
        blob=bytes.fromhex(match[1].decode('ascii'))
        def value(key,default):
            found=re.search(b'\\\\'+key+rb'(-?\d+)',raw); return int(found[1]) if found else default
        width=value(b'picwgoal',3000)*value(b'picscalex',100)//100
        height=value(b'pichgoal',2000)*value(b'picscaley',100)//100
        marker='AWIMAGE'+uuid.uuid4().hex.upper()
        records.append({'marker':marker,'data':blob,'ext':ext,'cx':max(1,width)*635,'cy':max(1,height)*635})
        pieces.extend([data[last:m.start()],b'{'+marker.encode('ascii')+b'}']); last=end
    pieces.append(data[last:])
    return b''.join(pieces),records

def restore_rtf_images(path,records):
    if not records: return
    package=Package(path); main=package.xml('word/document.xml'); rels=package.xml('word/_rels/document.xml.rels'); types=package.xml('[Content_Types].xml')
    wp='http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing'
    a='http://schemas.openxmlformats.org/drawingml/2006/main'; pic='http://schemas.openxmlformats.org/drawingml/2006/picture'
    for prefix,uri in [('wp',wp),('a',a),('pic',pic)]: ET.register_namespace(prefix,uri)
    maxid=max([int(n.get('id','0')) for n in main.iter('{'+wp+'}docPr')]+[0])
    nodes={text_of(p):p for p in main.iter(w('p')) if 'AWIMAGE' in text_of(p)}
    for i,record in enumerate(records,1):
        marker=record['marker']; matches=[p for text,p in nodes.items() if marker in text]
        if len(matches)!=1: raise RuntimeError('Impossibile ricollocare una immagine nel documento. Nessun risultato è stato salvato.')
        p=matches[0]; position=len(p)
        for child in list(p):
            if marker in text_of(child): position=min(position,list(p).index(child)); p.remove(child)
        rid='rIdProtectedImage'+str(i); part='media/protected'+str(i)+'.'+record['ext']; package.files['word/'+part]=record['data']
        ET.SubElement(rels,'{'+REL+'}Relationship',{'Id':rid,'Type':R+'/image','Target':part})
        if not any(n.get('Extension')==record['ext'] for n in types):
            ET.SubElement(types,'{'+CT+'}Default',{'Extension':record['ext'],'ContentType':{'jpeg':'image/jpeg','png':'image/png','wmf':'image/x-wmf','emf':'image/x-emf'}[record['ext']]})
        run=element('r'); drawing=element('drawing'); run.append(drawing)
        inline=ET.SubElement(drawing,'{'+wp+'}inline',{'distT':'0','distB':'0','distL':'0','distR':'0'})
        ET.SubElement(inline,'{'+wp+'}extent',{'cx':str(record['cx']),'cy':str(record['cy'])})
        ET.SubElement(inline,'{'+wp+'}docPr',{'id':str(maxid+i),'name':'Immagine '+str(i)})
        frame=ET.SubElement(inline,'{'+wp+'}cNvGraphicFramePr'); ET.SubElement(frame,'{'+a+'}graphicFrameLocks',{'noChangeAspect':'1'})
        graphic=ET.SubElement(inline,'{'+a+'}graphic'); gd=ET.SubElement(graphic,'{'+a+'}graphicData',{'uri':pic}); picture=ET.SubElement(gd,'{'+pic+'}pic')
        nv=ET.SubElement(picture,'{'+pic+'}nvPicPr'); ET.SubElement(nv,'{'+pic+'}cNvPr',{'id':'0','name':part}); ET.SubElement(nv,'{'+pic+'}cNvPicPr')
        fill=ET.SubElement(picture,'{'+pic+'}blipFill'); ET.SubElement(fill,'{'+a+'}blip',{'{'+R+'}embed':rid}); stretch=ET.SubElement(fill,'{'+a+'}stretch'); ET.SubElement(stretch,'{'+a+'}fillRect')
        sp=ET.SubElement(picture,'{'+pic+'}spPr'); xf=ET.SubElement(sp,'{'+a+'}xfrm'); ET.SubElement(xf,'{'+a+'}off',{'x':'0','y':'0'}); ET.SubElement(xf,'{'+a+'}ext',{'cx':str(record['cx']),'cy':str(record['cy'])}); geom=ET.SubElement(sp,'{'+a+'}prstGeom',{'prst':'rect'}); ET.SubElement(geom,'{'+a+'}avLst')
        p.insert(position,run)
    package.write(path)

def prepare(job):
    src=Path(job['input']).resolve(); workspace=Path(job['workspace']).resolve(); workspace.mkdir(parents=True,exist_ok=True)
    target=workspace/'prepared.docx'; engine=Path(job['engine']); fast_tables=0; warnings=[]
    progress(5,'Lettura del file originale…')
    if src.suffix.lower()=='.docx':
        target.write_bytes(src.read_bytes())
    else:
        import_path=src; image_records=[]
        if src.suffix.lower()=='.rtf':
            data=src.read_bytes()
            try:
                if b'{\\f2\\fnil\\fcharset0 Courier New;}' not in data or re.search(rb'\\(?:sect|landscape|pgwsxn|cols)\b',data): raise ValueError('Generic RTF')
                progress(12,'Conversione diretta delle tabelle RTF…')
                tables=rtf_tables.parse_source(data)
                if tables:
                    clean=rtf_tables.convert(data,tables)
                    import_path=workspace/'tables_flattened.rtf'; import_path.write_bytes(clean); fast_tables=len(tables)
            except (AssertionError,ValueError,IndexError):
                import_path=src
            protected,image_records=protect_rtf_images(import_path.read_bytes())
            if image_records:
                import_path=workspace/'pictures_protected.rtf'; import_path.write_bytes(protected)
        progress(24,'Preparazione del documento Word in background…')
        office=Office(engine,workspace)
        try: office.load(import_path); office.save(target)
        finally: office.finish()
        restore_rtf_images(target,image_records)
    progress(85,'Lettura del piè di pagina e dei titoli…')
    result=inspect_docx(target)
    result.update({'prepared':str(target),'fast_tables':fast_tables,'source_bytes':src.stat().st_size,'input':str(src),'warnings':warnings})
    progress(100,'Documento pronto. Puoi modificare il piè di pagina.')
    return result

CAPTIONS={'geometria','sezioni lorde','diagramma verifica stato limite ultimo flessione','diagramma verifica stato limite ultimo taglio','diagramma verifica stato limite esercizio quasi permanente freccia'}
def remove_images(package):
    """Elimina figure e didascalie; conserva testo tecnico e contenuto delle celle."""
    images=0; captions=0
    for name in list(package.files):
        if not (name.startswith('word/') and name.endswith('.xml') and name.split('/')[-1].startswith(('document','header','footer','footnotes','endnotes'))): continue
        root=package.xml(name); parents={c:p for p in root.iter() for c in p}
        image_paragraphs=[p for p in root.iter(w('p')) if any(n.tag in (w('drawing'),w('pict')) for n in p.iter())]
        for p in image_paragraphs:
            parent=parents.get(p)
            if parent is None or p not in list(parent): continue
            index=list(parent).index(p); previous=list(parent)[:index]
            for candidate in reversed(previous):
                if candidate.tag!=w('p'): break
                label=text_of(candidate).strip()
                if not label: continue
                style=attr(candidate.find('w:pPr/w:pStyle',NS),'val','').lower()
                if label.lower() in CAPTIONS or 'caption' in style or 'didascal' in style:
                    parent.remove(candidate); captions+=1
                break
            for node in list(p.iter()):
                if node.tag in (w('drawing'),w('pict')) and node in parents:
                    parents[node].remove(node); images+=1
            if not text_of(p).strip() and p.find('w:pPr/w:sectPr',NS) is None and p in list(parent): parent.remove(p)
        # I file già ritoccati possono avere didascalie senza la figura originale.
        # Non si cancellano celle, titoli contenenti parole simili o descrizioni generiche centrate.
        parents={c:p for p in root.iter() for c in p}
        for p in list(root.iter(w('p'))):
            parent=parents.get(p)
            if parent is None or parent.tag in (w('tc'),w('txbxContent')): continue
            label=text_of(p).strip().lower()
            style=attr(p.find('w:pPr/w:pStyle',NS),'val','').lower()
            if (label in CAPTIONS or 'caption' in style or 'didascal' in style) and not p.findall('.//w:sectPr',NS):
                parent.remove(p); captions+=1
    return images,captions

def content_width(main):
    widths=[]
    for sect in main.iter(w('sectPr')):
        page=sect.find(w('pgSz')); margin=sect.find(w('pgMar')); cols=sect.find(w('cols'))
        width=int(attr(page,'w','11906'))-int(attr(margin,'left','1440'))-int(attr(margin,'right','1440'))-int(attr(margin,'gutter','0'))
        n=int(attr(cols,'num','1')); spacing=int(attr(cols,'space','720'))
        widths.append((width-(n-1)*spacing)//max(n,1))
    return min(widths or [9026])

def text_paragraph(value,style='FlatTableText'):
    p=element('p'); pp=element('pPr'); pp.append(element('pStyle',val=style)); p.append(pp)
    run=element('r'); t=element('t'); t.set('{'+XML+'}space','preserve'); t.text=value; run.append(t); p.append(run)
    return p

def normalize_table_spacing(package):
    """Disattiva la compressione degli spazi e l'ereditarietà tipografica delle tabelle."""
    if 'word/settings.xml' in package.files:
        compat=package.xml('word/settings.xml').find(w('compat'))
        if compat is not None:
            # Questa compatibilità restringe gli spazi consecutivi anche nei font monospaziati.
            # Va rimossa: il motore può interpretarne la presenza anche con val="0".
            for setting in list(compat.findall(w('balanceSingleByteDoubleByteWidth'))): compat.remove(setting)
    for style in package.xml('word/styles.xml').findall(w('style')):
        if attr(style,'styleId')!='FlatTableText' and attr(style.find(w('name')),'val')!='Tabelle in testo': continue
        rp=style.find(w('rPr'))
        if rp is None: rp=element('rPr'); style.append(rp)
        for tag in ('rFonts','sz','szCs','kern','spacing','w','snapToGrid'):
            for old in list(rp.findall(w(tag))): rp.remove(old)
        rp.extend([element('rFonts',ascii='Courier New',hAnsi='Courier New',eastAsia='Courier New',cs='Courier New'),
                   element('spacing',val=0),element('w',val=100),element('kern',val=0),
                   element('sz',val=rtf_tables.FONT_HALF_POINTS),element('szCs',val=rtf_tables.FONT_HALF_POINTS),element('snapToGrid',val=0)])

def flatten_tables(package):
    main=package.xml('word/document.xml'); limit=max(20,content_width(main)//rtf_tables.CHARACTER_TWIPS-1)
    styles=package.xml('word/styles.xml')
    for s in list(styles):
        if attr(s,'styleId')=='FlatTableText': styles.remove(s)
    style=element('style',type='paragraph',styleId='FlatTableText'); style.append(element('name',val='Tabelle in testo'))
    pp=element('pPr'); pp.extend([element('spacing',before=0,after=0,line=150,lineRule='exact'),element('jc',val='left'),element('widowControl',val=0),element('keepNext',val=0),element('keepLines',val=0)]); style.append(pp)
    rp=element('rPr'); rp.extend([element('color',val='000000'),element('b',val=0),element('i',val=0),element('noProof')]); style.append(rp); styles.append(style)
    normalize_table_spacing(package)
    count=0; cells_count=0; wrapped=0
    for name in list(package.files):
        if not (name.startswith('word/') and name.endswith('.xml') and name.split('/')[-1].startswith(('document','header','footer','footnotes','endnotes'))): continue
        if name.startswith(('word/headerSTA','word/footerSTA')): continue
        root=package.xml(name)
        while True:
            tables=[t for t in root.iter(w('tbl')) if not t.findall('.//w:tbl',NS)]
            if not tables: break
            parents={c:p for p in root.iter() for c in p}
            for table in tables:
                rows=[]; pictures=[]; ncols=0
                for tr in table.findall(w('tr')):
                    cells=[]
                    before=int(attr(tr.find('w:trPr/w:gridBefore',NS),'val','0'))
                    cells.extend({'text':'','align':'left'} for _ in range(before))
                    for tc in tr.findall(w('tc')):
                        texts=[text_of(p).strip() for p in tc.findall(w('p'))]
                        align=attr(tc.find('w:p/w:pPr/w:jc',NS),'val','left'); align=align if align in ('left','right','center') else 'left'
                        value='\n'.join(texts).strip(); cells.append({'text':value,'align':align}); cells_count+=1
                        span=int(attr(tc.find('w:tcPr/w:gridSpan',NS),'val','1')); cells.extend({'text':'','align':'left'} for _ in range(span-1))
                        for p in tc.findall(w('p')):
                            for graphic in p.iter():
                                if graphic.tag in (w('drawing'),w('pict')):
                                    ip=element('p'); ir=element('r'); ir.append(copy.deepcopy(graphic)); ip.append(ir); pictures.append(ip)
                    ncols=max(ncols,len(cells)); rows.append({'header':tr.find('w:trPr/w:tblHeader',NS) is not None,'cells':cells})
                if not rows: parents[table].remove(table); continue
                for row in rows: row['cells'].extend({'text':'','align':'left'} for _ in range(ncols-len(row['cells'])))
                record={'rows':rows}
                try: rtf_tables.format_table(record,limit)
                except AssertionError:
                    # L'a capo modifica soltanto l'impaginazione; il testo di ogni cella viene ricontrollato.
                    rtf_tables.format_table(record,limit,allow_body_wrap=True); wrapped+=1
                parent=parents[table]; index=list(parent).index(table)
                for line in record['lines']: parent.insert(index,text_paragraph(line)); index+=1
                for picture in pictures: parent.insert(index,picture); index+=1
                parent.remove(table); count+=1
    return count,cells_count,wrapped

def replace_footers(package,options):
    main=package.xml('word/document.xml'); rels=package.xml('word/_rels/document.xml.rels'); types=package.xml('[Content_Types].xml')
    part='word/footerUnified.xml'; rid='rIdUnifiedFooter'
    existing={r.get('Id') for r in rels}
    while rid in existing: rid+='X'
    ET.SubElement(rels,'{'+REL+'}Relationship',{'Id':rid,'Type':R+'/footer','Target':'footerUnified.xml'})
    for e in list(types):
        if e.get('PartName')=='/'+part: types.remove(e)
    ET.SubElement(types,'{'+CT+'}Override',{'PartName':'/'+part,'ContentType':'application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml'})
    root=element('ftr'); p=element('p'); root.append(p); pp=element('pPr'); p.append(pp)
    width=content_width(main); tabs=element('tabs')
    if options.get('center',''): tabs.append(element('tab',val='center',pos=width//2))
    tabs.append(element('tab',val='right',pos=width)); pp.append(tabs)
    pp.extend([element('spacing',before=0,after=0),element('jc',val='left')])
    size=int(round(float(options.get('font_size',7))*2))
    def run_text(text):
        r=element('r'); rp=element('rPr'); rp.extend([element('rFonts',ascii='Arial',hAnsi='Arial',cs='Arial'),element('sz',val=size),element('szCs',val=size),element('color',val='000000')]); r.append(rp)
        for i,chunk in enumerate(text.split('\n')):
            if i: r.append(element('br'))
            t=element('t'); t.set('{'+XML+'}space','preserve'); t.text=chunk; r.append(t)
        p.append(r)
    keys=['left','center','right'] if options.get('center','') else ['left','right']
    for col,key in enumerate(keys):
        if col:
            r=element('r'); r.append(element('tab')); p.append(r)
        text=options.get(key,'')
        for item in re.split(r'(\{(?:pagina|pagine|file)\})',text):
            code={'{pagina}':'PAGE','{pagine}':'NUMPAGES','{file}':'FILENAME'}.get(item)
            if code:
                fld=element('fldSimple',instr=' '+code+' '); r=element('r'); rp=element('rPr'); rp.extend([element('rFonts',ascii='Arial',hAnsi='Arial'),element('sz',val=size)]); r.append(rp); t=element('t'); t.text='1' if code!='FILENAME' else Path(options.get('source_name','Documento')).stem; r.append(t); fld.append(r); p.append(fld)
            else: run_text(item)
    package.putxml(part,root)
    for sect in main.iter(w('sectPr')):
        if any(ref.get('{'+R+'}id') in options.get('protected_footers', ()) for ref in sect.findall(w('footerReference'))):
            continue
        for ref in list(sect.findall(w('footerReference'))): sect.remove(ref)
        for kind in ('default','even','first'):
            ref=element('footerReference',type=kind); ref.set('{'+R+'}id',rid); sect.insert(0,ref)
        margin=sect.find(w('pgMar'))
        if margin is not None:
            margin.set(w('footer'),'280')
            lines=max(options.get(k,'').count('\n')+1 for k in ('left','center','right'))
            margin.set(w('bottom'),str(max(int(attr(margin,'bottom','562')),280+int(size*10*1.3*lines)+100)))

def convert(job):
    start=time.monotonic(); prepared=Path(job['prepared']); workspace=Path(job['workspace']); output=Path(job['output']).resolve(); original=Path(job['input']).resolve()
    if output==original: raise ValueError('Scegliere un nome diverso dall’originale.')
    if output.suffix.lower()!='.docx': raise ValueError('Il file di destinazione deve avere estensione .docx.')
    options=job['options']; package=Package(prepared)
    main=package.xml('word/document.xml'); levels=style_levels(package)
    progress(12,'Applicazione delle opzioni…')
    # Riserva esattamente una pagina nel calcolo dei numeri del sommario e del totale pagine.
    sta = options.get('sta_cover') if options.get('add_cover') else None
    cover_marker = 'STA' + uuid.uuid4().hex[:12]
    front = options
    if sta:
        if not sta.get('subject', '').strip():
            raise ValueError('Inserire l’oggetto del cartiglio STA.')
        front = {**options, 'cover_title': cover_marker, 'cover_subtitle': ''}
    toc_marker,cover_inserted=document_structure.configure_front(main,levels,front)
    # In una riconversione la copertina STA già scelta è esclusa da ogni pulizia del corpo.
    body = main.find(w('body'))
    kept = document_structure.sta_table(body)
    if kept is not None:
        body.remove(kept)
    images,captions=remove_images(package) if options.get('remove_images') else (0,0)
    tables,cells,wrapped=flatten_tables(package)
    # L'impaginazione precede il calcolo del sommario. Alla fine si riconvertono anche i salti riscritti da Writer.
    heading1=0
    if options.get('heading_page_break',True):
        heading1=document_structure.paginate_body(main,levels,package.xml('word/styles.xml'),toc_marker)
    if kept is not None:
        body.insert(0,kept)
    protected = {r.get('Id') for r in package.xml('word/_rels/document.xml.rels')
                 if kept is not None and r.get('Target','').startswith('footerSTA')}
    replace_footers(package,{**options,'source_name':str(original),'protected_footers':protected})
    patched=workspace/'modified.docx'; package.write(patched)
    progress(45,'Impaginazione e aggiornamento del sommario…')
    office=Office(Path(job['engine']),workspace)
    final_temp=workspace/'final.docx'
    try:
        doc=office.load(patched)
        if options.get('add_toc',True):
            indexes=doc.getDocumentIndexes()
            for i in range(indexes.getCount()-1,-1,-1):
                index=indexes.getByIndex(i)
                if index.supportsService('com.sun.star.text.ContentIndex'): index.dispose()
            search=doc.createSearchDescriptor(); search.SearchString=toc_marker
            anchor=doc.findFirst(search)
            if anchor is None: raise RuntimeError('Posizione del sommario non trovata.')
            anchor.setString(''); cursor=doc.Text.createTextCursorByRange(anchor)
            # L'indice nativo esporta un campo TOC Word con numeri di pagina già calcolati.
            index=doc.createInstance('com.sun.star.text.ContentIndex'); index.Title='Sommario'; index.CreateFromOutline=True; index.CreateFromMarks=False; index.Level=int(options.get('toc_levels',3))
            doc.Text.insertTextContent(cursor,index,False)
            index.update()
        doc.refresh()
        for _ in range(2):
            for i in range(doc.getDocumentIndexes().getCount()): doc.getDocumentIndexes().getByIndex(i).update()
            doc.getTextFields().refresh()
        progress(80,'Scrittura e verifica del DOCX…')
        office.save(final_temp)
    finally: office.finish()
    final=Package(final_temp); final_main=final.xml('word/document.xml')
    # Conserva la stessa metrica anche dopo l'esportazione e alla riapertura in Word.
    normalize_table_spacing(final)
    remaining_tables=sum(1 for _ in final_main.iter(w('tbl')))
    if remaining_tables != int(kept is not None):
        raise RuntimeError('Verifica finale: numero di tabelle inatteso nel documento.')
    # Writer può omettere il carattere nei risultati dei campi: uniforma anche PAGE e NUMPAGES.
    for name in list(final.files):
        if re.fullmatch(r'word/footer[^/]*\.xml',name):
            footer=final.xml(name)
            if kept is not None and footer.find(w('tbl')) is not None: continue
            for run in footer.iter(w('r')):
                rp=run.find(w('rPr'))
                if rp is None: rp=element('rPr'); run.insert(0,rp)
                for tag in ('rFonts','sz','szCs'):
                    for old in list(rp.findall(w(tag))): rp.remove(old)
                size=int(round(float(options.get('font_size',7))*2))
                rp.extend([element('rFonts',ascii='Arial',hAnsi='Arial',cs='Arial'),element('sz',val=size),element('szCs',val=size)])
    # Permette il normale aggiornamento dei campi dopo successive modifiche in Word.
    if 'word/settings.xml' in final.files:
        settings=final.xml('word/settings.xml'); update=settings.find(w('updateFields'))
        if update is None: update=element('updateFields',val='true'); settings.append(update)
        else: update.set(w('val'),'true')
    if options.get('heading_page_break',True):
        document_structure.paginate_body(final_main,style_levels(final),final.xml('word/styles.xml'))
    if sta and cover_inserted:
        sta_cover.insert(final, Package(workspace/'TA-Template.dotx'), sta, cover_marker, output.name)
    # Il PDF di collaudo deve rappresentare il DOCX definitivo, inclusi i caratteri dei campi nel piè di pagina.
    if job.get('qa_pdf'):
        qa_input=workspace/'validated.docx'; final.write(qa_input)
        qa_office=Office(Path(job['engine']),workspace)
        try: qa_office.load(qa_input); qa_office.save(Path(job['qa_pdf']),pdf=True)
        finally: qa_office.finish()
    output.parent.mkdir(parents=True,exist_ok=True)
    staging=output.with_name('.'+output.name+'.'+uuid.uuid4().hex+'.tmp')
    try: final.write(staging); os.replace(staging,output)
    finally:
        if staging.exists(): staging.unlink()
    result={'output':str(output),'tables_converted':tables+job.get('fast_tables',0),'cells_converted':cells,'images_removed':images,'captions_removed':captions,'heading1_new_page':heading1,'wrapped_tables':wrapped,'source_bytes':original.stat().st_size,'output_bytes':output.stat().st_size,'seconds':round(time.monotonic()-start,1),'toc_added':bool(options.get('add_toc',True)),'cover_added':cover_inserted}
    progress(100,'Conversione completata.')
    return result

def main():
    job_path=Path(sys.argv[1]); job=json.loads(job_path.read_text(encoding='utf-8-sig'))
    result_path=Path(job['result'])
    try:
        result=prepare(job) if job['action']=='inspect' else convert(job)
        result_path.write_text(json.dumps({'ok':True,**result},ensure_ascii=False,indent=2),encoding='utf8')
    except Exception as e:
        result_path.write_text(json.dumps({'ok':False,'error':str(e),'detail':traceback.format_exc()},ensure_ascii=False,indent=2),encoding='utf8')
        print(traceback.format_exc(),file=sys.stderr); sys.exit(1)
if __name__=='__main__': main()
