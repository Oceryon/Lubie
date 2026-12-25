"""Publie la version web dans publication/web, prête pour une adresse en /Thymos/ (celle de GitHub Pages).

    python outils/publier-web.py [--base /Thymos/]
"""
import argparse
import base64
import hashlib
import re
import shutil
import subprocess
from pathlib import Path

RACINE = Path(__file__).resolve().parent.parent
SORTIE = RACINE / "publication" / "web"

lecteur = argparse.ArgumentParser()
lecteur.add_argument("--base", default="/Thymos/")
base = lecteur.parse_args().base

brut = RACINE / "publication" / "brut"
for dossier in (brut, SORTIE):
    shutil.rmtree(dossier, ignore_errors=True)
subprocess.run(["dotnet", "publish", str(RACINE / "src/Thymos.Web"), "-c", "Release", "-o", str(brut), "--nologo", "-v", "q"], check=True)
shutil.copytree(brut / "wwwroot", SORTIE)
shutil.rmtree(brut)

# GitHub Pages compresse lui-même et n'utilise pas ces copies.
for copie in [*SORTIE.rglob("*.br"), *SORTIE.rglob("*.gz")]:
    copie.unlink()

page = SORTIE / "index.html"
texte = page.read_text(encoding="utf-8")
assert '<base href="/" />' in texte, "balise base introuvable"
page.write_text(texte.replace('<base href="/" />', f'<base href="{base}" />'), encoding="utf-8", newline="\n")

# Le mode hors ligne vérifie l'empreinte de chaque fichier : celle de la page vient de changer.
empreinte = "sha256-" + base64.b64encode(hashlib.sha256(page.read_bytes()).digest()).decode()
manifeste = SORTIE / "service-worker-assets.js"
texte, nombre = re.subn(r'("hash":\s*")[^"]+(",\s*"url":\s*"index\.html")', lambda m: m[1] + empreinte + m[2], manifeste.read_text(encoding="utf-8"))
assert nombre == 1, "index.html absent du manifeste hors ligne"
manifeste.write_text(texte, encoding="utf-8", newline="\n")

# Une adresse intérieure rechargée (/Thymos/bilan) tombe sur 404.html : c'est la même page, qui se débrouille.
shutil.copy(page, SORTIE / "404.html")
# Sans ce fichier, GitHub Pages ignore les dossiers qui commencent par un tiret bas, dont _framework.
(SORTIE / ".nojekyll").touch()
print(f"{sum(f.stat().st_size for f in SORTIE.rglob('*') if f.is_file()) / 1e6:.1f} Mo dans {SORTIE}")
