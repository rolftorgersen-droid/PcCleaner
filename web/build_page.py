"""
Bygger filerna till rolfit.se/program/pccleaner/ (körs av GitHub Actions):
  index.html              nedladdningssidan
  version.json            läses av PcCleaner för att hitta uppdateringar
  pccleaner-icon.png  ikonen

  python web/build_page.py <version> <installationsfil> <utmapp>
"""
import datetime
import html
import json
import os
import re
import shutil
import sys

BASE = "https://rolfit.se/program/pccleaner/"
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)


def sections(changelog: str):
    """[(version, datum, text)] i den ordning de står i CHANGELOG.md."""
    parts = re.split(r"(?m)^## \[([^\]]+)\][^\n]*?(?:–\s*(\S+))?\s*$", changelog)
    out = []
    for i in range(1, len(parts), 3):
        out.append((parts[i].strip(), (parts[i + 1] or "").strip(), parts[i + 2].strip()))
    return out


def inline(text: str) -> str:
    t = html.escape(text, quote=False)
    t = re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", t)
    t = re.sub(r"\*(.+?)\*", r"<em>\1</em>", t)
    t = re.sub(r"`(.+?)`", r"<code>\1</code>", t)
    return t


def to_html(md: str) -> str:
    items, para = [], []
    for line in md.splitlines():
        line = line.strip()
        if line.startswith("- "):
            items.append(line[2:])
        elif line and items:
            items[-1] += " " + line
        elif line:
            para.append(line)
    out = ""
    if para:
        out += "<p>" + inline(" ".join(para)) + "</p>"
    if items:
        out += "<ul>" + "".join(f"<li>{inline(i)}</li>" for i in items) + "</ul>"
    return out or "<p>Förbättringar och rättningar.</p>"


def plain(md: str) -> str:
    t = re.sub(r"\*\*|`", "", md)
    t = re.sub(r"(?<!\w)\*(.+?)\*", r"\1", t)
    return t.strip()


def main():
    # Windows-konsolen i bygget använder annars cp1252 och klarar inte alla tecken.
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    version, setup, outdir = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(ROOT, "CHANGELOG.md"), encoding="utf-8") as f:
        secs = sections(f.read())

    current = next((s for s in secs if s[0] == version), (version, "", ""))
    today = datetime.date.today().isoformat()
    filename = os.path.basename(setup)
    size_mb = os.path.getsize(setup) / 1048576 if os.path.exists(setup) else 0

    history = "".join(
        f"<details><summary>Version {html.escape(v)}<small>{html.escape(d)}</small></summary>{to_html(t)}</details>"
        for v, d, t in secs if v != version
    ) or "<p>Inga tidigare versioner.</p>"

    with open(os.path.join(HERE, "template.html"), encoding="utf-8") as f:
        page = f.read()
    page = (page.replace("{{VERSION}}", html.escape(version))
                .replace("{{DATE}}", html.escape(current[1] or today))
                .replace("{{SIZE}}", f"{size_mb:.0f} MB" if size_mb else "Installationsfil")
                .replace("{{FILE}}", html.escape(filename))
                .replace("{{NOTES}}", to_html(current[2]))
                .replace("{{HISTORY}}", history)
                .replace("{{YEAR}}", str(datetime.date.today().year)))
    with open(os.path.join(outdir, "index.html"), "w", encoding="utf-8", newline="\n") as f:
        f.write(page)

    info = {
        "version": version,
        "url": BASE + filename,
        "notes": plain(current[2]),
        "page": BASE,
        "date": current[1] or today,
    }
    with open(os.path.join(outdir, "version.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(info, f, ensure_ascii=False, indent=2)

    shutil.copy(os.path.join(HERE, "pccleaner-icon.png"), outdir)
    if os.path.exists(setup):
        shutil.copy(setup, outdir)
    print(json.dumps(info, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
