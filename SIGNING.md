# Signing VekzyTweaks.exe

Windows SmartScreen warns about any exe that isn't signed with a code-signing
certificate, or whose certificate hasn't built up a reputation yet. The only
thing that removes the warning is a real certificate tied to a verified
identity. A self-signed certificate does **not** help.

The build workflow (`.github/workflows/build.yml`) is set up for it: once the
two secrets below exist, every release you tag gets signed automatically by
GitHub Actions.

## Getting a certificate

| Option | Cost | Notes |
| --- | --- | --- |
| [SignPath Foundation](https://signpath.org/) | Free | For open-source projects. You apply with the repo; they sign releases through their own GitHub integration. |
| [Azure Trusted Signing](https://azure.microsoft.com/products/trusted-signing) | About $10 / month | Microsoft's own signing service. Identity check required; check whether it's open to individuals in your country. Signs through a GitHub Action instead of a .pfx file. |
| OV / EV certificate from a CA (Certum, Sectigo, DigiCert...) | About $70-400 / year | Certum's open-source certificate is the cheapest. Most now ship on a hardware key or a cloud service instead of a .pfx file. |

If you end up with SignPath or Azure Trusted Signing, swap the **Sign** step in
`.github/workflows/build.yml` for their GitHub Action. Their docs show the
exact step.

## Turning on signing with a .pfx file

1. Base64-encode the certificate (PowerShell):
   `[Convert]::ToBase64String([IO.File]::ReadAllBytes("cert.pfx")) | Set-Clipboard`
2. On GitHub: **Settings → Secrets and variables → Actions → New repository secret**
   - `SIGN_PFX_BASE64`: paste the base64 text
   - `SIGN_PFX_PASSWORD`: the certificate's password
3. Tag a release (`git tag v3.4.1 && git push origin v3.4.1`). The workflow builds,
   tests, signs, and attaches the signed exe to the release.

Never commit the .pfx itself to the repo.

## Until then: proving a download is genuine

Releases built by the workflow get a build attestation: public proof that the
exe was built by GitHub Actions from this repo's source. Anyone can check that
the exe they downloaded is exactly that build:

```
gh attestation verify VekzyTweaks.exe --repo Vekzy-dev/Vekzytweaks
```

Each release also has `VekzyTweaks.exe.sha256` to compare against
`Get-FileHash VekzyTweaks.exe`.
