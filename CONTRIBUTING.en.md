# Contributing

[日本語](CONTRIBUTING.md) | English

Bug reports, suggestions, and pull requests for Shaderlyn are welcome.

## Reporting issues

- **False positives (diagnostics reported on valid shaders)** are the most severe bugs in this tool.
  Use the "False Positive" issue template and include the full diagnostic message along with a minimal shader that reproduces it.
- **False negatives (missing diagnostics on invalid shaders)** are also bugs. Including the error output from Unity (FXC / DXC) makes verification much easier.
- Do not report security vulnerabilities in public issues. Follow [SECURITY.md](SECURITY.en.md) instead.

## Getting started with development

[.NET 10 SDK](https://dotnet.microsoft.com/download) is required.

```bash
dotnet build
dotnet test
```

- **All warnings are treated as errors** (`TreatWarningsAsErrors`). Public members without XML documentation comments (`///`) will fail the build.
- **Binaries are distributed with Native AOT.** Code that relies on reflection is rejected at build time (`IsAotCompatible`).
- To run the VS Code extension, run `npm install` in `editors/vscode`, then select **Launch VS Code Extension** from VS Code's Run and Debug view.
- Both the Visual Studio extension and Rider plugin bundle the language server. Publish the language server first.
  (On Windows, add the Visual Studio Installer folder to `PATH`, as Native AOT linking uses `vswhere.exe`.)

  ```sh
  dotnet publish src/Shaderlyn.LanguageServer.App -c Release -r win-x64 -o <language-server-folder>
  ```

- Build the Visual Studio extension using MSBuild from Visual Studio 2026's "Visual Studio extension development" workload, and deploy it to the experimental instance (`Exp`).
  If you do not run `/updateconfiguration` after deployment, the extension may not appear in Manage Extensions. If it is disabled, enable it in Manage Extensions.

  ```sh
  msbuild editors/visualstudio/Shaderlyn.VisualStudio/Shaderlyn.VisualStudio.csproj -restore -p:DeployExtension=true -p:VSSDKTargetPlatformRegRootSuffix=Exp -p:ShaderlynServerDirectory=<language-server-folder>
  devenv /rootsuffix Exp /updateconfiguration
  devenv /rootsuffix Exp <folder-to-open>
  ```

  In Debug builds, setting the `SHADERLYN_LSP_LOG` environment variable to a directory writes LSP traffic logs there.
- Build the Rider plugin with JDK 21 and Gradle 9.9 (Gradle is not committed to the repository). `runIde` launches a sandboxed Rider instance with the plugin installed.

  ```sh
  cd editors/rider
  gradle runIde -PriderLocalPath=<Rider-folder> -PserverDirectory=<language-server-folder> -PopenPath=<folder-to-open>
  ```

  `gradle verifyPlugin` runs Plugin Verifier compatibility checks (required for JetBrains Marketplace review).
  It fails if internal APIs are used or if there are plugin ID issues (such as containing a product name).

- UI behavior of the Visual Studio extension and Rider plugin is not covered by automated tests. When modifying the language server or editor extensions, manually verify the following:
  - Opening a `.shader` shows diagnostics, editing and saving updates them, and quick fixes work. In Visual Studio, hover and completion also work.
  - In Visual Studio 2026 with HLSL Tools installed, `.hlsl` files display both HLSL Tools diagnostics and Shaderlyn diagnostics side by side.
  - In Visual Studio 2022, closing the IDE with a shader tab open and reopening it still shows diagnostics and hover (tab restoration on startup).
  - Setting a non-existent path in the extension's server executable setting notifies the user and continues running with the bundled language server.
- Tests pass without Unity installed. Verification tests that use an actual Unity installation are skipped when Unity is not found.
- Verification against public DirectX 12 samples (checking for false positives) runs only when you fetch the corpus and pass it via an environment variable. The corpus is not committed to the repository (`.work/` is git-ignored).

  ```sh
  node tools/corpus/fetch.mjs
  SHADERLYN_HLSL_CORPUS=.work/corpus dotnet test --filter "FullyQualifiedName~ExternalCorpusTests"
  ```

  The list of diagnostics is written to `.work/corpus/report-<name>.txt`.
- The GLSL built-in function and variable table (`src/Shaderlyn.Semantics/Symbols/GlslBuiltins.g.txt`) is generated from glslang.
  glslang is not committed to the repository; download it from [glslang releases](https://github.com/KhronosGroup/glslang/releases) and pass the executable path via an environment variable.
  The glslang version used to generate the table is recorded at the top of the file.

  ```sh
  # Regenerate the table
  GLSLANG=<path-to-glslang> node tools/glsl/builtins.mjs

  # Verify regeneration produces no diff and all function calls in the GLSL corpus resolve
  SHADERLYN_GLSLANG=<path-to-glslang> SHADERLYN_GLSL_CORPUS=.work/corpus dotnet test --filter "FullyQualifiedName~GlslBuiltinsTests"
  ```
- The system-value semantics table (`src/Shaderlyn.Semantics/Symbols/SystemValueSemantics.g.txt`, used by `CF0302`) is generated by compiling combinations with FXC, DXC, and slangc. FXC and DXC come from the Windows SDK; pass `slangc` via an environment variable or `PATH`.
  Because it compiles thousands of combinations, it takes some time. The compiler versions used are recorded at the top of the file.

  ```sh
  SHADERLYN_SLANGC=<path-to-slangc> node tools/semantics/system-values.mjs .work/system-values
  # Regenerate only the table from saved compilation results
  node tools/semantics/system-values.mjs .work/system-values --reuse
  ```
- Verify that no errors or warnings (false positives) are reported on the GLSL corpus (Vulkan and GLSL ES shaders):

  ```sh
  node tools/corpus/fetch.mjs --only=glsl
  SHADERLYN_GLSL_CORPUS=.work/corpus dotnet test --filter "FullyQualifiedName~GlslCorpusTests"
  ```
- If Unity is installed, verification against Unity's bundled shaders (~400 files) also runs. Because it is slow, you can exclude it during routine checks:

  ```sh
  # Routine test run (~20 seconds)
  dotnet test --filter "FullyQualifiedName!~CorpusTests&FullyQualifiedName!~AnalysisSnapshotTests"

  # Check Unity bundled shaders for false positives and exceptions (~10 minutes)
  dotnet test --filter "FullyQualifiedName~CorpusTests&FullyQualifiedName!~ExternalCorpusTests&FullyQualifiedName!~UnityProbeCorpusTests"

  # Compare all diagnostics against a recorded snapshot (not committed; diffs are written to <path>.received)
  SHADERLYN_SNAPSHOT=.work/snapshot/unity.txt dotnet test --filter "FullyQualifiedName~AnalysisSnapshotTests"

  # Compare compiler selection against real Unity measurements (ShaderProbePack report)
  SHADERLYN_UNITY_PROBE=<probe-project-folder> dotnet test --filter "FullyQualifiedName~UnityProbeCorpusTests"
  ```

  When the snapshot differs, verify that diagnostic IDs and locations have not changed (for wording-only changes) before replacing the snapshot with `.received`.

## Adding or modifying rules

When adding a built-in rule, tests will fail until all of the following are in place:

| Requirement | Verified by |
| --- | --- |
| Registration in `BuiltInAnalyzers.All` | `BuiltInAnalyzerRegistrationTests` |
| Triggering shader fixture `tests/Shaderlyn.Tests/fixtures/rules/<ID>.shader` | `RuleFixtureTests` |
| Rule documentation `docs/en/rules/<ID>.md` (heading and default severity must match implementation) | `RuleDocumentationTests` |
| Entry in [docs/en/rules/README.md](docs/en/rules/README.md) | `RuleDocumentationTests` |

Additional guidelines:

- **When information needed for a check is incomplete, do not report an error; skip the check and report why via a diagnostic.** For example, when an `#include` cannot be resolved, do not report identifiers from it as "undeclared"; instead report that dependent files could not be loaded so the check was skipped.
- **Do not guess rules.** Whenever possible, verify behavior against the actual compiler (Unity).
- Record user-visible behavior changes under **Unreleased** in [CHANGELOG.md](CHANGELOG.en.md).
- **Start new types and members as `internal`.** Libraries under `src/` are distributed via NuGet, so anything `public` becomes a contract with custom rule authors.
  Only make types `public` if they are needed to write custom rules. The public API is recorded in `tests/Shaderlyn.Tests/PublicApi.txt`, and `PublicApiTests` fails if it changes. For intentional API changes, run that test with `SHADERLYN_UPDATE_PUBLIC_API=1` and include the updated diff in your PR.

## Changing the design

Design decisions and rejected alternatives are documented in [docs/en/internals/design-decisions.md](docs/en/internals/design-decisions.md).
Implementation specifications for conditional compilation (symbols) are in the [appendix of conditional compilation](docs/en/guide/conditional-compilation.md#appendix-implementation-details).
For changes that overturn existing decisions or introduce new mechanisms, open an issue to discuss them first.
Once a decision is reached, update those documents to match the current implementation.

## Pull requests

- Keep each pull request focused on a single change.
- Verify that `dotnet build` and `dotnet test` pass locally.
- Code comments and commit messages are written in Japanese, and documentation is maintained in English and Japanese. Contributions in either language are welcome.

## Releasing (for maintainers)

Pushing a tag starting with `v` triggers [release.yml](.github/workflows/release.yml) to perform the following steps (it cannot be triggered manually):

1. Build the CLI and language server with Native AOT for 6 platforms, verify language server startup, and package the VS Code extension `.vsix` files.
2. Package the Visual Studio extension `.vsix` (bundling `win-x64` and `win-arm64` language servers) and 6 OS/CPU `.zip` archives for the Rider plugin.
3. Once all builds succeed, publish the NuGet packages for `src/` libraries to nuget.org.
4. Create a GitHub Release, attach all archives, `.vsix`, `.zip`, and checksums, and publish the VS Code extension to the VS Code Marketplace.
5. Publish the Visual Studio extension to the Visual Studio Marketplace and the Rider plugin to the JetBrains Marketplace.

Steps:

1. Change the **Unreleased** heading in [CHANGELOG.md](CHANGELOG.en.md) to the release version and date.
2. Write the release summary in `docs/releases/v<version>.md` (see "Release summary" below) and commit it together with step 1.
3. Tag and push, e.g. `git tag v0.1.0` and `git push origin v0.1.0`.

### Release summary

The top of each GitHub Release body is populated from the corresponding version file in [docs/releases](docs/releases), followed by the PR list generated by GitHub.
If the file does not exist or lacks the `---` separator between English and Japanese, the release workflow stops before publishing to NuGet.

- Write the English section first, followed by a `---` line and the matching Japanese section.
- Include a one-line summary and 3 to 7 bullet points for notable changes, bolding the key highlights.
- If there are breaking changes, add a bullet linking to the migration guide.
- End with a link to that version's heading in `CHANGELOG.md`. On the English side, note `(in Japanese)` if linking to a Japanese-only page.
- In Japanese, use nominal endings (e.g., `〜に対応`, `〜を追加`, `〜が使用可能`).

Refer to previous version files for formatting examples.

NuGet publishing uses Trusted Publishing with no stored API keys. Before the first release:

1. On nuget.org, open **Trusted Publishing** from your user menu and add a policy:
   Repository Owner `OmojiP`, Repository `shaderlyn`, Workflow File `release.yml` (filename only, no path), Environment left empty.
   Since the first publish creates new package IDs, allow publishing new packages in the scope (matching `Shaderlyn.*`).
2. Add your nuget.org profile name (not email address) as the repository secret `NUGET_USER`.

Policies created for private repositories may start in a temporary 7-day state; publishing once during that window makes the policy permanent.
If it expires, you can extend it on nuget.org.
Packages published to nuget.org cannot be deleted (only unlisted), so ensure CI passes before pushing a tag.

VS Code Marketplace and Visual Studio Marketplace also use Trusted Publishing (no Azure DevOps PAT).
Before the first release, open publisher `OmojiP` in the [Marketplace Publisher Management portal](https://marketplace.visualstudio.com/manage/publishers) and create a policy under **Trusted Publishing**: Repository Owner `OmojiP`, Repository `shaderlyn`, Workflow `release.yml`, Environment empty.
A single policy covers both the VS Code extension (`vsce publish --oidc`) and the Visual Studio extension (`VsixPublisher.exe publish -oidc`).
Versions published to VS Code Marketplace cannot be overwritten; Visual Studio Marketplace overwrites if the same version is published again.

For JetBrains Marketplace, only the initial version must be uploaded manually via the web UI.
Accept the Developer Agreement and create a vendor profile on [JetBrains Marketplace](https://plugins.jetbrains.com/), then upload `shaderlyn-rider-<version>-<OS>-<CPU>.zip` from the release (license: MIT; source URL: this repository).
Once approved, create a token under **My Tokens** in your profile and store it in the repository secret `JETBRAINS_MARKETPLACE_TOKEN`.
Subsequent releases automatically upload all 6 zips to the Marketplace (nothing is uploaded while the secret is unset). Publication occurs after Marketplace review.

The release workflow signs Rider zips with the author's certificate ([tools/rider/sign-zips.sh](tools/rider/sign-zips.sh)).
Unsigned zips trigger an IDE warning during installation. Before the first release, generate a certificate and private key and store them in repository secrets.
Keep the private key and passphrase outside the repository.

```sh
# Private key (prompts for a passphrase)
openssl genpkey -aes-256-cbc -algorithm RSA -out private_encrypted.pem -pkeyopt rsa_keygen_bits:4096
# Certificate (valid for 10 years). In Git Bash, set MSYS_NO_PATHCONV=1 so /CN=... is not rewritten as a path
MSYS_NO_PATHCONV=1 openssl req -key private_encrypted.pem -new -x509 -days 3650 -out chain.crt -subj "/CN=OmojiP"
```

| Secret | Value |
| --- | --- |
| `JETBRAINS_CERTIFICATE_CHAIN` | Contents of `chain.crt` (starting with `-----BEGIN CERTIFICATE-----`) |
| `JETBRAINS_PRIVATE_KEY` | Contents of `private_encrypted.pem` (starting with `-----BEGIN ENCRYPTED PRIVATE KEY-----`) |
| `JETBRAINS_PRIVATE_KEY_PASSWORD` | Passphrase for the private key |

While these secrets are not configured, zips are left unsigned with a warning. CI also exercises the signing process on every run using a disposable key.

All distributions include [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
Whenever you incorporate data or code from another project, add its attribution to `THIRD-PARTY-NOTICES.txt`.
