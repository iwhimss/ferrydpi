"""Generate Strings.resx (English, neutral) and Strings.tr.resx from strings.tsv.

strings.tsv columns: key <TAB> english <TAB> turkish. Lines starting with '#' are comments.
Use '\\n' inside a cell for a line break. Every key must have both languages.

Usage: python tools/gen_resx.py
"""
import pathlib
import sys
from xml.sax.saxutils import escape

ROOT = pathlib.Path(__file__).resolve().parent.parent
RES = ROOT / "src" / "Ferrydpi.App" / "Resources"

HEADER = """<?xml version="1.0" encoding="utf-8"?>
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
"""


def main() -> int:
    rows = []
    seen = set()
    for n, line in enumerate((RES / "strings.tsv").read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 3 or not all(p.strip() for p in parts):
            print(f"strings.tsv:{n}: expected 3 non-empty tab-separated columns", file=sys.stderr)
            return 1
        key = parts[0].strip()
        if key in seen:
            print(f"strings.tsv:{n}: duplicate key {key}", file=sys.stderr)
            return 1
        seen.add(key)
        rows.append((key, parts[1].replace("\\n", "\n"), parts[2].replace("\\n", "\n")))

    for suffix, col in (("", 1), (".tr", 2)):
        out = [HEADER]
        for row in rows:
            out.append(f'  <data name="{escape(row[0])}" xml:space="preserve"><value>{escape(row[col])}</value></data>\n')
        out.append("</root>\n")
        (RES / f"Strings{suffix}.resx").write_text("".join(out), encoding="utf-8")
    print(f"{len(rows)} strings written")
    return 0


if __name__ == "__main__":
    sys.exit(main())
