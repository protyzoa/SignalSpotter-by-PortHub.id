"""Builds src/SignalSpotter.Core/Data/oui.tsv.gz from the IEEE MAC address registries.

Download the three CSV files first (public data, https://standards-oui.ieee.org):
    oui/oui.csv      MA-L, 24-bit prefixes
    oui28/mam.csv    MA-M, 28-bit prefixes
    oui36/oui36.csv  MA-S, 36-bit prefixes

Usage:
    python tools/build_oui.py <folder with the csv files>

Output: gzip text, one "<hex prefix>\t<vendor>" line per assignment, sorted. The prefix length
(6, 7 or 9 hex digits) says which registry it came from. Vendor names are shortened (legal
suffixes such as "Co., Ltd." removed; all-caps names title-cased) so they fit a table column.
"""
import csv, datetime, gzip, os, re, sys

FILES = ["oui.csv", "mam.csv", "oui36.csv"]
SKIP = {"ieee registration authority", "private"}

SUFFIX = re.compile(
    r"[\s,.]+(co|company|corp|corporation|inc|incorporated|ltd|limited|llc|l\.l\.c|gmbh|ag|sa|s\.a|"
    r"bv|b\.v|nv|n\.v|plc|pte|pty|srl|s\.r\.l|spa|s\.p\.a|oy|ab|as|a/s|kk|k\.k|sas|s\.a\.s|"
    r"sdn\s*bhd|bhd|pvt|private|tbk|jsc|ojsc|zao|ooo)\.?$",
    re.IGNORECASE)


def shorten(name: str) -> str:
    name = " ".join(name.replace(" ", " ").split()).strip(" ,.")
    prev = None
    while prev != name:
        prev = name
        name = SUFFIX.sub("", name).strip(" ,.&")
    if name.isupper():
        # "HUAWEI TECHNOLOGIES" -> "Huawei Technologies", keep short/hyphenated tokens (ZTE, TP-LINK).
        name = " ".join(w if len(w) <= 3 or re.search(r"[-0-9&]", w) else w.capitalize()
                        for w in name.split())
    return name or prev


def main(folder: str) -> None:
    rows = {}
    for f in FILES:
        with open(os.path.join(folder, f), encoding="utf-8", newline="") as h:
            for r in csv.DictReader(h):
                org = (r["Organization Name"] or "").strip()
                if org.lower() in SKIP:
                    continue
                rows[r["Assignment"].strip().upper()] = shorten(org)

    out = os.path.join(os.path.dirname(__file__), "..", "src", "SignalSpotter.Core", "Data", "oui.tsv.gz")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    lines = [f"# IEEE MA-L/MA-M/MA-S, built {datetime.date.today().isoformat()}"]
    lines += [f"{k}\t{v}" for k, v in sorted(rows.items())]
    with gzip.open(out, "wt", encoding="utf-8", newline="\n", compresslevel=9) as g:
        g.write("\n".join(lines) + "\n")
    print(f"{len(rows)} prefixes -> {os.path.normpath(out)} ({os.path.getsize(out) // 1024} KB)")


if __name__ == "__main__":
    main(sys.argv[1])
