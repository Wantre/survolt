"""Construit le site en deux langues à partir de page.html.

Dans page.html : [[français||anglais]] choisit la langue, {{nom}} vient de version.json.
python site/construire.py            écrit site/public/index.html et site/public/en/index.html
python site/construire.py Survolt.exe  met d'abord version.json à jour d'après l'exe publié
"""
import hashlib, json, os, re, sys

ICI = os.path.dirname(os.path.abspath(__file__)); INFOS = os.path.join(ICI, "version.json")


def insecables(t):
    """Espaces insécables du français : ponctuation haute, guillemets et unités."""
    t = re.sub(r" ([?!;])", "\u202f\\1", t); t = re.sub(r" ([:»])", "\u00a0\\1", t); t = t.replace("« ", "«\u00a0")
    return re.sub(r"(\d) (?=(?:Mo|Go|ms|s|%|FPS|Hz|fois|bits|millions|M/s|\d{3})\b|%)", "\\1\u00a0", t)


def main():
    infos = json.load(open(INFOS, encoding="utf-8"))
    if len(sys.argv) > 1:
        b = open(sys.argv[1], "rb").read(); infos.update(version=re.search(r"<Version>(.+?)</Version>", open(os.path.join(ICI, "..", "src", "Survolt.App", "Survolt.App.csproj"), encoding="utf-8").read())[1], octets=len(b), sha256=hashlib.sha256(b).hexdigest().upper()); json.dump(infos, open(INFOS, "w", encoding="utf-8"), indent=2); print("version.json à jour")
    mo = round(infos["octets"] / 2**20); page = open(os.path.join(ICI, "page.html"), encoding="utf-8").read()
    for i, (langue, sortie, racine) in enumerate((("fr", "index.html", ""), ("en", "en/index.html", "../"))):
        t = re.sub(r"\[\[(.*?)\|\|(.*?)\]\]", lambda m: insecables(m[1]) if i == 0 else m[2], page, flags=re.S)
        for k, v in {**infos, "mo": mo, "racine": racine, "langue": langue}.items(): t = t.replace("{{" + k + "}}", str(v))
        reste = re.findall(r"\{\{\w+\}\}|\[\[|\]\]", t)
        if reste: sys.exit(f"Balises non remplacées ({langue}) : {reste[:5]}")
        d = os.path.join(ICI, "public", sortie); os.makedirs(os.path.dirname(d), exist_ok=True); open(d, "w", encoding="utf-8", newline="\n").write(t); print(sortie, len(t) // 1024, "Ko")


main()
