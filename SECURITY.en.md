# Security

[日本語](SECURITY.md) | English

## Supported versions

Fixes target the latest release. The CLI, VS Code extension, and NuGet packages (`Shaderlyn.*`) share one version number, and security fixes ship across all of them under the same version.
If you are using an older version, please verify whether the issue reproduces on the latest release.

## Reporting a vulnerability

**Do not report vulnerabilities in public issues or pull requests.**
Use **Report a vulnerability** under the repository's **Security** tab to submit a private report.
Please include the following details if possible:

- Affected version (output of `shaderlyn --version` or the referenced NuGet package version)
- Steps to reproduce and the files needed to reproduce the issue
- Expected impact

Once received, we will review the report and reply with an estimated fix timeline.
Please do not disclose the vulnerability publicly until a fix has been released.
