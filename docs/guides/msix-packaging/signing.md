---
title: Signing & Certificates
description: Configure MSIX package signing with local .pfx certificates, auto-generated test certificates, RFC 3161 timestamping, Azure Code Signing, and Key Vault.
---

# Signing & Certificates

Signing is disabled by default (`MsixSigningEnabled=false`). When enabled, `SignMsix` signs the primary artifact (`.msix` in single-package mode or `.msixbundle` in bundle mode) using `WinAppSdkSignAppxPackage` from `Microsoft.Windows.SDK.BuildTools.MSIX`.

## 1. Local `.pfx` Certificate + Timestamping

Provide a `.pfx` file path and password, plus an optional RFC 3161 timestamp server URL:

```xml
<PropertyGroup>
  <MsixSigningEnabled>true</MsixSigningEnabled>
  <MsixCertificatePath>$(MSBuildProjectDirectory)\certs\signing.pfx</MsixCertificatePath>
  <MsixCertificatePassword>$(SigningCertPassword)</MsixCertificatePassword>
  <MsixTimestampUrl>http://timestamp.digicert.com</MsixTimestampUrl>
  <MsixTimestampDigestAlgorithm>SHA256</MsixTimestampDigestAlgorithm>
  <MsixHashAlgorithmId>SHA256</MsixHashAlgorithmId>
</PropertyGroup>
```

Pass secrets via environment variables or CI command-line properties (`-p:MsixCertificatePassword=...`) rather than committing passwords into project files.

### Publisher & Certificate Validation

By default (`MsixValidateSigningCertificate=true`), `SignMsix` validates the `.pfx` file and checks that its certificate subject matches `Identity/@Publisher` in the merged `AppxManifest.xml` before calling `SignTool.exe` (`WinAppSdkValidateSigningCertificate` and `WinAppSdkValidatePublisherName`). Set `<MsixValidateSigningCertificate>false</MsixValidateSigningCertificate>` only if you intentionally need to bypass pre-sign validation.

## 2. Certificate Store Thumbprint Signing

Sign using a certificate already installed in the Windows Certificate Store (such as a smart-card, HSM, or machine cert) by setting `MsixCertificateThumbprint` to its SHA-1 thumbprint:

```xml
<PropertyGroup>
  <MsixSigningEnabled>true</MsixSigningEnabled>
  <MsixCertificateThumbprint>0123456789ABCDEF0123456789ABCDEF01234567</MsixCertificateThumbprint>
  <MsixTimestampUrl>http://timestamp.digicert.com</MsixTimestampUrl>
</PropertyGroup>
```

## 3. Auto-Generated Dev Test Certificate

For local testing and CI smoke builds without managing a `.pfx` file, enable `MsixGenerateTestCertificate`:

```xml
<PropertyGroup>
  <MsixSigningEnabled>true</MsixSigningEnabled>
  <MsixGenerateTestCertificate>true</MsixGenerateTestCertificate>
</PropertyGroup>
```

When `MsixSigningEnabled=true`, `MsixGenerateTestCertificate=true`, and no certificate path, thumbprint, or Azure signing mode is configured:

1. `GenerateMsixTestCertificate` reads `Identity/@Publisher` from the merged `AppxManifest.xml`.
2. `WinAppSdkGenerateDisposableSigningCertificate` generates a disposable self-signed code-signing certificate in-process matching that publisher (no PowerShell invocation required).
3. `SignMsix` signs the package by thumbprint, optionally exports the public `.cer` certificate, and removes the disposable certificate via `WinAppSdkRemoveDisposableSigningCertificate` (even if signing fails).

## 4. Azure Code Signing (Trusted Signing)

Sign packages in CI without storing certificate files by enabling `MsixAzureCodeSigningEnabled` (`SignMsix` runs `WinAppSdkValidateAzureCodeSigningVersion` before signing):

```xml
<PropertyGroup>
  <MsixSigningEnabled>true</MsixSigningEnabled>
  <MsixAzureCodeSigningEnabled>true</MsixAzureCodeSigningEnabled>
  <MsixAzureCodeSigningDlibPath>$(TrustedSigningDlibPath)</MsixAzureCodeSigningDlibPath>
  <MsixAzureCodeSigningEndpoint>https://eus.codesigning.azure.net/</MsixAzureCodeSigningEndpoint>
  <MsixAzureCodeSigningAccountName>my-signing-account</MsixAzureCodeSigningAccountName>
  <MsixAzureCodeSigningCertificateProfileName>my-cert-profile</MsixAzureCodeSigningCertificateProfileName>
  <MsixTimestampUrl>http://timestamp.acs.microsoft.com</MsixTimestampUrl>
</PropertyGroup>
```

## 5. Azure Key Vault Signing

Alternatively, sign using a certificate stored in Azure Key Vault (`SignMsix` runs `WinAppSdkValidateAzureKeyVaultVersion` before signing):

```xml
<PropertyGroup>
  <MsixSigningEnabled>true</MsixSigningEnabled>
  <MsixAzureKeyVaultEnabled>true</MsixAzureKeyVaultEnabled>
  <MsixAzureKeyVaultDlibPath>$(AzureKeyVaultDlibPath)</MsixAzureKeyVaultDlibPath>
  <MsixAzureKeyVaultUrl>https://my-vault.vault.azure.net/</MsixAzureKeyVaultUrl>
  <MsixAzureKeyVaultCertificateId>my-msix-cert</MsixAzureKeyVaultCertificateId>
  <MsixTimestampUrl>http://timestamp.digicert.com</MsixTimestampUrl>
</PropertyGroup>
```

When either Azure signing mode is enabled, a local `.pfx` file is not required and local `.pfx` publisher validation is skipped.
