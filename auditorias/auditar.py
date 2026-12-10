#!/usr/bin/env python3
"""Auditoría DevSecOps determinista de VirGo.

Revisa la rama remota indicada (por defecto origin/main) de los dos repos sin hacer checkout,
con reglas fijas. Mismo commit = mismo resultado en cualquier computadora.

Uso:
    python auditorias/auditar.py --backend RUTA_VirGO_Backend --movil RUTA_VirGO_Movil [--ref origin/main] [--sin-fetch]
"""
from __future__ import annotations

import argparse
import re
import subprocess
import sys
from datetime import date


def git(repo: str, *args: str) -> str:
    result = subprocess.run(["git", "-C", repo, *args], capture_output=True, text=True, encoding="utf-8", errors="replace")
    return result.stdout if result.returncode == 0 else ""


class Repo:
    def __init__(self, path: str, ref: str, fetch: bool):
        self.path = path
        self.ref = ref
        if fetch:
            subprocess.run(["git", "-C", path, "fetch", "-q", "origin"], check=False)
        self.sha = git(path, "rev-parse", "--short", ref).strip()
        if not self.sha:
            sys.exit(f"No se encontró {ref} en {path}")
        self.files = git(path, "ls-tree", "-r", "--name-only", ref).splitlines()

    def show(self, file: str) -> str:
        return git(self.path, "show", f"{self.ref}:{file}")

    def find(self, pattern: str) -> list[str]:
        rx = re.compile(pattern)
        return [f for f in self.files if rx.search(f)]

    def grep(self, regex: str, *pathspecs: str) -> list[str]:
        """Devuelve coincidencias 'archivo:línea' (sin el prefijo del ref)."""
        out = git(self.path, "grep", "-n", "-I", "-E", regex, self.ref, "--", *(pathspecs or ["."]))
        hits = []
        for line in out.splitlines():
            line = line[len(self.ref) + 1:] if line.startswith(self.ref + ":") else line
            parts = line.split(":", 2)
            if len(parts) >= 2:
                hits.append(f"{parts[0]}:{parts[1]}")
        return hits


def repo_variable(repo_path: str, name: str) -> str | None:
    """Lee una variable de Actions del repo con gh. None si no se puede leer."""
    url = git(repo_path, "remote", "get-url", "origin").strip()
    m = re.search(r"github\.com[:/]([^/]+/[^/.]+)", url)
    if not m:
        return None
    result = subprocess.run(["gh", "api", f"repos/{m.group(1)}/actions/variables/{name}", "--jq", ".value"],
                            capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode == 0:
        return result.stdout.strip()
    # 404: la variable no existe, equivale a no activada.
    return "" if "404" in (result.stdout + result.stderr) else None


def first(hits: list[str]) -> str:
    return hits[0] if hits else ""


def control(name: str, ok: bool, evidence: str, missing: str) -> tuple[str, int, str]:
    return name, 1 if ok else 0, evidence if ok else f"No encontrado: {missing}"


def backend_controls(r: Repo) -> list[tuple[str, int, str]]:
    wf = ".github/workflows/"
    ci = r.show(wf + "api-ci.yml")
    sec = r.show(wf + "security.yml")
    deploy = r.show(wf + "api-deploy.yml")
    tpl = r.show("VirGo-API/infra/template.yaml")
    codeql = r.find(r"^\.github/workflows/api-codeql\.ya?ml$")
    src = "VirGo-API/src"
    jwt = r.grep(r"AddJwtBearer", src)
    roles = r.grep(r"Authorize\(Roles", src)
    refresh = r.grep(r"HttpPost\(\"refresh\"\)", src + "/VirGo.Api/Controllers")
    mfa = r.grep(r"mfa/verify", src)
    waf_code = "AWS::WAFv2::WebACL" in tpl
    waf_flag = repo_variable(r.path, "ENABLE_WAF") if waf_code else None
    waf = waf_code and (waf_flag or "").lower() == "true"
    pentest = r.find(r"(?i)pentest.*\.(md|pdf)$")
    return [
        control("SAST (CodeQL/Semgrep en CI)", bool(codeql) and "semgrep" in ci.lower(),
                f"{codeql[0] if codeql else ''} + api-ci.yml (semgrep)", "workflow api-codeql y semgrep en api-ci.yml"),
        control("DAST (OWASP ZAP en CI)", "zap" in ci.lower(), "api-ci.yml (zap)", "ZAP en api-ci.yml"),
        control("Escaneo de secretos (Gitleaks)", "gitleaks" in sec.lower(), "security.yml (gitleaks)", "gitleaks en security.yml"),
        control("Revisión de dependencias", "dependency-review-action" in sec and ".github/dependabot.yml" in r.files,
                "security.yml (dependency-review-action) + .github/dependabot.yml", "dependency-review y dependabot.yml"),
        control("Escaneo de IaC (cfn-lint/Checkov)", "cfn-lint" in ci and "checkov" in ci.lower(), "api-ci.yml (cfn-lint + checkov)", "cfn-lint y checkov en api-ci.yml"),
        control("Validación de entrada", bool(r.grep(r"\[(Required|StringLength|EmailAddress|Range|MaxLength)", src)) and bool(r.grep(r"\$jsonSchema", "VirGo-API/db/schema")),
                f"{first(r.grep(r'\[(Required|StringLength|EmailAddress|Range|MaxLength)', src))} + db/schema ($jsonSchema)", "atributos de validación y $jsonSchema"),
        control("Autenticación y autorización (JWT, refresh, roles)", bool(jwt and roles and refresh),
                f"{first(jwt)} · {first(roles)} · {first(refresh)}", "AddJwtBearer, Authorize(Roles) y refresh"),
        control("Rate limiting", bool(r.grep(r"AddRateLimiter", src)), first(r.grep(r"AddRateLimiter", src)), "AddRateLimiter"),
        control("TLS/HTTPS obligatorio", "aws:SecureTransport" in tpl, "infra/template.yaml (aws:SecureTransport)", "aws:SecureTransport en template.yaml"),
        control("Mínimo privilegio (IAM acotado, OIDC)", "id-token: write" in deploy and "role-to-assume" in deploy,
                "api-deploy.yml (id-token: write + role-to-assume)", "OIDC en api-deploy.yml"),
        control("Observabilidad (logs, métricas, alarmas)", "AWS::CloudWatch::Alarm" in tpl and "Tracing: Active" in tpl,
                "infra/template.yaml (CloudWatch::Alarm + Tracing: Active)", "alarmas y tracing en template.yaml"),
        control("Logs sin datos personales", bool(r.grep(r"Mask(ed)?Address|MaskEmail", src)), first(r.grep(r"Mask(ed)?Address|MaskEmail", src)), "enmascarado de correos en logs"),
        control("WAF delante de la API", waf, "infra/template.yaml (AWS::WAFv2::WebACL) + variable ENABLE_WAF=true",
                "AWS::WAFv2::WebACL en template.yaml" if not waf_code
                else ("variable ENABLE_WAF=true (no se pudo leer con gh)" if waf_flag is None else f"WAF no activado (ENABLE_WAF={waf_flag or 'sin definir'})")),
        control("Pentest externo documentado", bool(pentest), first(pentest), "informe de pentest (*pentest*.md/pdf)"),
        control("MFA", bool(mfa), first(mfa), "endpoint mfa/verify"),
    ]


def movil_controls(r: Repo) -> list[tuple[str, int, str]]:
    base = "VirGo-Movil/"
    manifest_path = base + "app/src/main/AndroidManifest.xml"
    manifest = r.show(manifest_path)
    nsc = r.show(base + "app/src/main/res/xml/network_security_config.xml")
    gradle = r.show(base + "app/build.gradle.kts")
    sec = r.show(".github/workflows/security.yml")
    release = r.show(".github/workflows/movil-release.yml")
    codeql = r.find(r"^\.github/workflows/movil-codeql\.ya?ml$")
    keystores = r.find(r"\.(jks|keystore)$")
    perms = set(re.findall(r'uses-permission[^>]*android:name="android\.permission\.([A-Z_]+)"', manifest))
    allowed = {"INTERNET", "ACCESS_COARSE_LOCATION", "POST_NOTIFICATIONS", "ACCESS_NETWORK_STATE"}
    exported = re.findall(r'android:exported="true"', manifest)
    keystore = r.grep(r"android-keystore://", base)
    root = r.grep(r"(RootDetect|isRooted|IntegrityManager|PlayIntegrity|[Rr]ootDetector)", base + "app/src/main", base + "core")
    mfa = r.grep(r"auth/mfa/verify", base)
    return [
        control("HTTPS obligatorio sin cleartext", 'cleartextTrafficPermitted="false"' in nsc, "network_security_config.xml (cleartextTrafficPermitted=false)", "cleartextTrafficPermitted=false"),
        control("Certificate pinning", "<pin-set" in nsc, "network_security_config.xml (<pin-set>)", "<pin-set>"),
        control("Token cifrado (Tink + Android Keystore)", bool(keystore), first(keystore), "android-keystore:// con Tink"),
        control("Respaldo desactivado", 'android:allowBackup="false"' in manifest, manifest_path + " (allowBackup=false)", "allowBackup=false"),
        control("Ofuscación R8 en release", "isMinifyEnabled = true" in gradle, "app/build.gradle.kts (isMinifyEnabled = true)", "isMinifyEnabled = true"),
        control("Solo el launcher exportado", len(exported) == 1, f"{manifest_path} ({len(exported)} componente exportado)", f"{len(exported)} componentes exportados (debe ser 1)"),
        control("Permisos mínimos", bool(perms) and perms <= allowed, f"{manifest_path} ({', '.join(sorted(perms))})", f"permisos extra: {', '.join(sorted(perms - allowed))}"),
        control("Gitleaks + dependency-review en CI", "gitleaks" in sec.lower() and "dependency-review-action" in sec, "security.yml (gitleaks + dependency-review-action)", "gitleaks y dependency-review"),
        control("CodeQL en CI", bool(codeql), first(codeql), "workflow movil-codeql"),
        control("Firma de release con secretos (sin keystore en repo)", "SIGNING_KEYSTORE" in release and not keystores,
                "movil-release.yml (secrets.SIGNING_*) y sin .jks/.keystore versionados", f"keystore versionado: {first(keystores)}" if keystores else "firma con secretos"),
        control("Play Integrity o detección de root", bool(root), first(root), "detector de root o Play Integrity"),
        control("MFA", bool(mfa), first(mfa), "llamada a auth/mfa/verify"),
    ]


def report(title: str, r: Repo, rows: list[tuple[str, int, str]]) -> None:
    ok = sum(score for _, score, _ in rows)
    print(f"## {title}\n")
    print(f"**Commit:** `{r.sha}` ({r.ref}) · **Fecha:** {date.today().isoformat()}\n")
    print("| # | Control | Resultado | Evidencia |\n|---|---|---|---|")
    for i, (name, score, evidence) in enumerate(rows, 1):
        print(f"| {i} | {name} | {score} | {evidence.replace('|', '/')} |")
    print(f"\n**Resultado:** {ok}/{len(rows)} = {ok * 100 / len(rows):.1f} %\n")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--backend", required=True)
    parser.add_argument("--movil", required=True)
    parser.add_argument("--ref", default="origin/main")
    parser.add_argument("--sin-fetch", action="store_true", help="no hacer git fetch")
    args = parser.parse_args()
    backend = Repo(args.backend, args.ref, not args.sin_fetch)
    movil = Repo(args.movil, args.ref, not args.sin_fetch)
    print("# Auditoría DevSecOps de VirGo (script determinista)\n")
    report("Backend (VirGO_Backend)", backend, backend_controls(backend))
    report("Móvil (VirGO_Movil)", movil, movil_controls(movil))


if __name__ == "__main__":
    main()
