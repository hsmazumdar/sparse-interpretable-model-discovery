"""Convert a simple markdown file (headings, paragraphs, bullets, pipe tables) to docx. Usage: md IN.md OUT.docx"""
import sys
from docx import Document
from docx.shared import Pt, Inches
import os, re
doc = Document(); lines = open(sys.argv[1]).read().splitlines(); i = 0
while i < len(lines):
    l = lines[i]
    if l.startswith("|"):
        rows = []
        while i < len(lines) and lines[i].startswith("|"):
            c = [x.strip() for x in lines[i].strip().strip("|").split("|")]
            if not all(set(x) <= set("-: ") for x in c): rows.append(c)
            i += 1
        t = doc.add_table(rows=len(rows), cols=len(rows[0])); t.style = "Table Grid"
        for r, row in enumerate(rows):
            for k, v in enumerate(row[:len(rows[0])]):
                cell = t.cell(r, k); cell.text = v.replace("**", "")
                for p in cell.paragraphs:
                    for run in p.runs: run.font.size = Pt(8); run.bold = (r == 0)
        continue
    m = re.match(r"!\[.*\]\((.*)\)", l)
    if m: doc.add_picture(os.path.join(os.path.dirname(sys.argv[1]), m.group(1)), width=Inches(6.0)); i += 1; continue
    if l.startswith("#"):
        n = len(l) - len(l.lstrip("#")); doc.add_heading(l.lstrip("#").strip(), level=min(n, 3))
    elif l.startswith(("- ", "* ")): doc.add_paragraph(l[2:].replace("**", "").replace("`", ""), style="List Bullet")
    elif l.strip(): doc.add_paragraph(l.replace("**", "").replace("`", ""))
    i += 1
doc.save(sys.argv[2])
