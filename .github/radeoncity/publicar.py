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


def api(method, endpoint, payload=None, archive=None):
    command = ["gh", "api", "--method", method, "-H", "Cache-Control: no-cache", endpoint]
    if payload is not None:
        command += ["--input", "-"]
    if archive is not None:
        command += ["-H", "Content-Type: application/zip", "--input", str(archive)]
    result = subprocess.run(command, input=json.dumps(payload) if payload is not None else None,
                            capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError(f"GitHub {method} {endpoint}: {result.stderr.strip()}")
    return json.loads(result.stdout)


def releases_by_tag():
    result = api("GET", f"repos/{REPO}/releases?per_page=100")
    return {release["tag_name"]: release for release in result}


def upload(release, path):
    from urllib.parse import quote
    url = f"https://uploads.github.com/repos/{REPO}/releases/{int(release['id'])}/assets?name={quote(path.name)}"
    asset = api("POST", url, archive=path)
    if asset["name"] != path.name or asset["size"] != path.stat().st_size or asset["state"] != "uploaded":
        raise RuntimeError(f"Upload incompleto de {path.name}")
    print(f"Arquivo enviado: {path.name}", flush=True)


def verify_assets(release, paths):
    expected = {p.name: (p.stat().st_size, digest(p)) for p in paths}
    for _ in range(8):
        current = api("GET", f"repos/{REPO}/releases/{int(release['id'])}")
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
            release = api("POST", f"repos/{REPO}/releases", {
                "tag_name": tag, "target_commitish": source, "draft": True, "make_latest": "false",
                "name": f"Radeon City {version}{subtitle}", "prerelease": version == "0.7.4",
                "body": Path(f".github/radeoncity/notas/{version}.md").read_text(encoding="utf-8"),
            })
            if release.get("tag_name") != tag or not release.get("id"):
                raise RuntimeError(f"O GitHub não retornou o ID do rascunho para {tag}.")
        if release["draft"]:
            present = {asset["name"] for asset in release["assets"]}
            for path in paths:
                if path.name not in present:
                    upload(release, path)
        verify_assets(release, paths)
        existing[tag] = release
    for version in ORDER:
        tag = release_tag(version)
        release = existing[tag]
        published = api("PATCH", f"repos/{REPO}/releases/{int(release['id'])}",
                        {"draft": False, "make_latest": "true" if tag == LATEST else "false"})
        if published.get("draft") or published.get("tag_name") != tag:
            raise RuntimeError(f"A publicação de {tag} não foi confirmada.")
        print(published["html_url"], flush=True)
    stable = api("GET", f"repos/{REPO}/releases/latest")
    if stable["tag_name"] != LATEST:
        raise RuntimeError(f"A versão atual ficou em {stable['tag_name']}")
    print("Releases publicados. Versão atual: " + stable["html_url"], flush=True)


if __name__ == "__main__":
    main()
