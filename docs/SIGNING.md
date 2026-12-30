# Signing WinWid for distribution

An unsigned MSI cannot show a verified publisher. [Microsoft explains SmartScreen reputation](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation). A valid signature identifies the publisher and protects integrity, but new files can still receive a reputation warning. Keep Windows protection enabled.

## Signing an MSI release

1. Obtain a publicly trusted code-signing identity for your actual name or business. Complete identity verification with a certification authority. A self-signed certificate will not establish public trust.
2. For the included script, use a certificate available in the Windows current-user Personal store with its provider or hardware token, plus Windows SDK SignTool on PATH. Never paste a private key, PIN or password into chat. For a managed signing service, use its provider-specific tools at the same two signing stages.
3. Quit the portable WinWid app before building. Run the following from a Windows SDK Developer PowerShell using your certificate thumbprint and your provider's RFC 3161 timestamp URL.

```powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Select-Object Subject, Thumbprint, NotAfter
.\sign-release.ps1 -Thumbprint '<certificate thumbprint>' -TimestampServer '<timestamp service URL>'
```

The script builds and signs winwid_engine.dll and WinWid.exe, packages them in WinWid-Setup.msi and signs the installer. It requests SHA-256 signatures and timestamps and verifies each artifact under the Authenticode policy. See [Microsoft SignTool guidance](https://learn.microsoft.com/en-us/windows/win32/seccrypto/using-signtool-to-sign-a-file).

Only distribute after both signatures and timestamps verify and the displayed publisher matches the intended signer. Rebuilding after signing produces new, unsigned files. The project does not contain signing credentials. The signed release path requires testing with a real identity.

Another distribution option is a Microsoft Store MSIX release through Partner Center. The current WiX MSI does not implement that packaging path.
