import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import subprocess
import time
from zipfile import ZipFile

REPO = "Motatech2009/RadeonCity"
LATEST = "v0.7.3"
NAMES = {
    "0.7.0": "RadeonCity_0.7.0_UI_Moderna_RX7600.zip",
    "0.7.1": "RadeonCity_0.7.1_Sherex_2.5.28_RX7600.zip",
    "0.7.2": "RadeonCity_0.7.2_Windows_RX7600.zip",
    "0.7.3": "RadeonCity_0.7.3_Windows_RX7600.zip",
    "0.7.4": "RadeonCity_0.7.4_Montagem_Portatil_RX7600.zip",
}
ORDER = ["0.7.0", "0.7.1", "0.7.2", "0.7.4", "0.7.3"]
LINUX = Path("linux/RadeonCity_Linux_Experimental_Sherex_2.5.28.zip")


def gh(*args):
    return subprocess.check_output(["gh", *args], text=True).strip()


def release_tag(version):
    return "v" + version + ("-portatil-teste" if version == "0.7.4" else "")


def digest(path):
    with path.open("rb") as stream:
        return "sha256:" + hashlib.file_digest(stream, "sha256").hexdigest()


def verify_windows(path, version):
    with ZipFile(path) as package:
        if package.testzip() is not None:
            raise RuntimeError(f"ZIP corrompido: {path}")
        paths = [PurePosixPath(name.replace(chr(92), "/")) for name in package.namelist()]
        if any(p.is_absolute() or ".." in p.parts for p in paths):
            raise RuntimeError(f"Caminho inválido em {path}")
        names = {str(p).casefold() for p in paths}
        required = {"RadeonCity.exe", "LEIA-PRIMEIRO.md", "RUNTIME/vodka-radeoncity-0.6.1.exe"}
        if version == "0.7.4":
            required.add("Montar-Portatil.ps1")
        roots = {p.parent for p in paths if p.name.casefold() == "radeoncity.exe"}
        if not any(all(str(root / name).casefold() in names for name in required) for root in roots):
            raise RuntimeError(f"Arquivos ausentes em {path}: {sorted(required)}; executáveis: {sorted(map(str, roots))}")
        if any("lafy/" in p.lower() or p.lower().endswith("/game_scarlett_master.exe") for p in names):
            raise RuntimeError(f"Conteúdo externo no ZIP {path}")


def releases():
    return json.loads(gh("api", f"repos/{REPO}/releases", "--paginate", "--slurp"))


def releases_by_tag():
    return {r["tag_name"]: r for page in releases() for r in page}


def verify_assets(release, paths):
    expected = {p.name: (p.stat().st_size, digest(p)) for p in paths}
    for _ in range(8):
        current = json.loads(gh("api", f"repos/{REPO}/releases/{release['id']}"))
        actual = {a["name"]: (a["size"], a.get("digest")) for a in current["assets"] if a["state"] == "uploaded"}
        if actual == expected:
            return
        time.sleep(2)
    raise RuntimeError(f"Não foi possível verificar todos os bytes de {release['tag_name']}")


def main():
    if os.environ.get("GITHUB_REPOSITORY") != REPO or os.environ.get("GITHUB_REF") != "refs/heads/publicacao/serie-07":
        raise RuntimeError("Repositório ou branch incorreto.")
    source = os.environ["RC_RELEASE_SOURCE"]
    if digest(LINUX) != "sha256:1ce9355a637f8c6fd577cb780cc033857cfb2733eb914a7b0ca146a7a8ddbb71":
        raise RuntimeError("O kit Linux não corresponde ao arquivo validado.")
    assets = {}
    for version, name in NAMES.items():
        p = Path("artifacts") / ("windows-" + version) / name
        verify_windows(p, version)
        assets[version] = [p] + ([LINUX] if version == "0.7.3" else [])
    existing = releases_by_tag()
    for version in ORDER:
        tag = release_tag(version)
        release = existing.get(tag)
        if release and release["target_commitish"] != source:
            raise RuntimeError(f"Release {tag} existente. Ela precisa ser revisada antes de qualquer alteração.")
    for version in ORDER:
        tag = release_tag(version)
        paths = assets[version]
        release = existing.get(tag)
        if not release:
            subtitle = " · montagem portátil experimental" if version == "0.7.4" else ""
            flags = ["--prerelease"] if version == "0.7.4" else []
            gh("release", "create", tag, "--repo", REPO, "--target", source, "--draft", "--latest=false",
               "--title", f"Radeon City {version}{subtitle}", "--notes-file",
               f".github/radeoncity/notas/{version}.md", *flags)
            release = releases_by_tag()[tag]
        if release["draft"]:
            present = {a["name"] for a in release["assets"]}
            for p in paths:
                if p.name not in present:
                    gh("release", "upload", tag, str(p), "--repo", REPO)
        verify_assets(release, paths)
    for version in ORDER:
        tag = release_tag(version)
        flags = ["--latest"] if tag == LATEST else ["--latest=false"]
        print(gh("release", "edit", tag, "--repo", REPO, "--draft=false", *flags), flush=True)
    stable = json.loads(gh("api", f"repos/{REPO}/releases/latest"))
    if stable["tag_name"] != LATEST:
        raise RuntimeError(f"A versão atual ficou em {stable['tag_name']}")
    print("Releases publicados. Versão atual: " + stable["html_url"], flush=True)


if __name__ == "__main__":
    main()
