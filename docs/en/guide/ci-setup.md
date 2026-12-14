# CI Setup

[日本語](../../guide/ci-setup.md) | English

This guide explains how to analyze a private Unity project repository with GitHub Actions. It uses GitHub-hosted runners as the default approach and also covers using a self-hosted runner.

**Use both approaches only in private repositories.**

- With a GitHub-hosted runner, `--unity-generate` exports Unity package headers and license notices into your repository. Because those files and license notices are committed to the repository, restrict this approach to private repositories.
- With a self-hosted runner, pull request code executes on the runner machine. For security reasons, restrict self-hosted runners to private repositories and only pull requests from trusted contributors.

## Table of contents

- [CI Setup](#ci-setup)
  - [Table of contents](#table-of-contents)
  - [1. Running on a GitHub-hosted runner](#1-running-on-a-github-hosted-runner)
    - [1-1. Generate Unity files](#1-1-generate-unity-files)
    - [1-2. Without custom rules](#1-2-without-custom-rules)
    - [1-3. Using a custom-rules CLI](#1-3-using-a-custom-rules-cli)
  - [2. Releasing a custom-rules CLI](#2-releasing-a-custom-rules-cli)
  - [3. Setting up a self-hosted runner](#3-setting-up-a-self-hosted-runner)
    - [3-1. Create `Library`](#3-1-create-library)
    - [3-2. Register the machine as a runner](#3-2-register-the-machine-as-a-runner)
    - [3-3. Install GitHub CLI (`gh`) on the machine](#3-3-install-github-cli-gh-on-the-machine)
  - [4. Configuring the self-hosted runner workflow](#4-configuring-the-self-hosted-runner-workflow)
    - [4-1. Register a token](#4-1-register-a-token)
    - [4-2. Workflow](#4-2-workflow)
  - [5. Using the cache on a self-hosted runner](#5-using-the-cache-on-a-self-hosted-runner)
    - [5-1. Create a cache directory](#5-1-create-a-cache-directory)
    - [5-2. Add `--cache` to the workflow](#5-2-add---cache-to-the-workflow)
    - [5-3. Verify cache usage](#5-3-verify-cache-usage)
    - [Notes on caching](#notes-on-caching)
  - [Related](#related)

---

## 1. Running on a GitHub-hosted runner

With this approach, you do not install Unity Editor or maintain `Library` on the runner. Instead, you analyze shaders using files exported by `--unity-generate` and committed to your private repository. Because the generated files contain Unity package and Editor headers along with license notices, keep the repository private.

### 1-1. Generate Unity files

On a machine where the project has been opened in Unity, run the following from the project root:

```bash
shaderlyn --unity-project . --unity-generate .shaderlyn/unity
```

Inspect the generated files, then point `.shaderlyn.yaml` to the folder:

```yaml
version: 1
unity:
  generated: .shaderlyn/unity
```

Commit `.shaderlyn/unity` and `.shaderlyn.yaml` to your private repository. Whenever you update the Unity version or packages, regenerate and commit the files again. For licensing details, see [Unity: Analyzing on a machine without Library or Unity Editor](environments/unity.md#analyzing-on-a-machine-without-library-or-unity-editor).

Add `.shaderlyn-cache.json` to `.gitignore` so the cache file created by the workflow is not committed.

### 1-2. Without custom rules

Create `.github/workflows/shaders.yml` with the workflow below. Because GitHub-hosted runners start with a fresh environment on every run, `actions/cache` carries the Shaderlyn analysis cache between runs.

```yaml
name: Shaders

on: pull_request

permissions:
  contents: read

jobs:
  analyze:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v7

      - uses: actions/cache@v6
        with:
          path: .shaderlyn-cache.json
          key: shaderlyn-${{ runner.os }}-${{ github.ref }}-${{ github.run_id }}
          restore-keys: |
            shaderlyn-${{ runner.os }}-${{ github.ref }}-

      - uses: OmojiP/shaderlyn/action@v0.3.6
        with:
          paths: Assets/Shaders
          unity-project: .
          cache: .shaderlyn-cache.json
          version: v0.3.6
          upload-sarif: false
```

`actions/cache` restores the previous analysis cache and saves the updated cache after the job finishes. The key includes the runner OS, branch ref, and run ID so runs on the same PR reuse the previous cache. On the first run no cache exists, so all files are analyzed and saved at the end; on subsequent runs unchanged files are skipped. Check the workflow log to confirm the cache is restored. Varying the key per run updates the cache without overwriting immutable cache entries. See [GitHub Actions dependency caching](https://docs.github.com/en/actions/reference/workflows-and-actions/dependency-caching) for details.

### 1-3. Using a custom-rules CLI

Release your custom-rules CLI from a private repository and download it on the GitHub-hosted runner. The example below runs `my-shaderlyn-win-x64.zip` (built in Section 2) on `windows-latest`.

Because the CLI lives in a separate private repository from the Unity project, you need a personal access token (PAT) rather than `GITHUB_TOKEN`. On GitHub, open `Profile > Settings > Developer settings > Personal access tokens > Fine-grained tokens`, set the resource owner to the account owning the CLI repository, select only that private repository, and grant `Contents: Read-only`. In the Unity project's private repository, open `Settings > Secrets and variables > Actions > Secrets > New repository secret` and save the token as `SHADERLYN_TOKEN`. GitHub-hosted runners include `gh` ([Using GitHub CLI in workflows](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-github-cli)); pass the token via `GH_TOKEN` when downloading from the private release.

The following `.github/workflows/shaders.yml` downloads the CLI, analyzes shaders, and caches results:

```yaml
name: Shaders

on: pull_request

permissions:
  contents: read

jobs:
  analyze:
    runs-on: windows-latest
    env:
      SHADERLYN_REPOSITORY: your-org/my-shaderlyn
      SHADERLYN_VERSION: v1.0.0-r1

    steps:
      - uses: actions/checkout@v7

      - uses: actions/cache@v6
        with:
          path: .shaderlyn-cache.json
          key: shaderlyn-${{ runner.os }}-${{ github.ref }}-${{ github.run_id }}
          restore-keys: |
            shaderlyn-${{ runner.os }}-${{ github.ref }}-

      - name: Download custom-rules CLI
        shell: pwsh
        env:
          GH_TOKEN: ${{ secrets.SHADERLYN_TOKEN }}
        run: |
          gh release download $env:SHADERLYN_VERSION `
            --repo $env:SHADERLYN_REPOSITORY `
            --pattern my-shaderlyn-win-x64.zip `
            --dir $env:RUNNER_TEMP `
            --clobber
          if ($LASTEXITCODE -ne 0) { exit 1 }
          Expand-Archive "$env:RUNNER_TEMP\my-shaderlyn-win-x64.zip" -DestinationPath $env:RUNNER_TEMP -Force

      - name: Analyze shaders
        shell: pwsh
        run: |
          & "$env:RUNNER_TEMP\my-shaderlyn.exe" Assets/Shaders --unity-project . --format github `
            --cache .shaderlyn-cache.json
          $code = $LASTEXITCODE

          switch ($code) {
            0       { Write-Output "No issues found." }
            1       { Write-Output "::error::Shader analysis found issues."; exit 1 }
            default { Write-Output "::error::Shaderlyn failed (exit code $code)."; exit 1 }
          }
```

Set `SHADERLYN_REPOSITORY` to `owner/repository` for your CLI repo and `SHADERLYN_VERSION` to the release tag. To run on another OS, attach a build for that OS to the release and match the runner and archive name accordingly.

---

## 2. Releasing a custom-rules CLI

If you use custom rules, build and release your CLI tool. Skip this section if you only use built-in rules.

Add or replace `.github/workflows/release.yml` so pushing a version tag builds and publishes a release:

```yaml
name: Release

# Trigger when pushing a tag starting with v
on:
  push:
    tags: ["v*"]

# Write permission to create releases
permissions:
  contents: write

jobs:
  release:
    # Match the runner OS (Windows) for Native AOT builds
    # windows-latest includes MSVC required for AOT linking
    runs-on: windows-latest

    steps:
      # step1: Check out repository source
      - uses: actions/checkout@v7

      # step2: Set up the dotnet CLI
      - uses: actions/setup-dotnet@v6
        with:
          dotnet-version: "10.0.x"

      # step3: Run custom rule tests (Shaderlyn packages restore from nuget.org)
      - name: dotnet test
        run: dotnet test --configuration Release

      # step4: Publish the custom-rules CLI with Native AOT
      - name: AOT publish
        run: >
          dotnet publish rules/MyShaderRules.Cli/MyShaderRules.Cli.csproj
          --configuration Release
          --runtime win-x64
          --output artifacts

      # step5: Zip only the executable from publish output
      - name: zip
        shell: pwsh
        run: Compress-Archive -Path artifacts/my-shaderlyn.exe -DestinationPath my-shaderlyn-win-x64.zip

      # step6: Create a release and attach the zip
      - uses: softprops/action-gh-release@v3
        with:
          files: my-shaderlyn-win-x64.zip
          # Fail if the archive is missing
          fail_on_unmatched_files: true
```

Push a tag and confirm `my-shaderlyn-win-x64.zip` is attached to the release:

```bash
git tag v1.0.0-r1
git push origin v1.0.0-r1
```

---

## 3. Setting up a self-hosted runner

Choose this approach if you want to use your Unity project's `Library/PackageCache` directly on the runner machine. Because PR code runs on that machine, use this only in private repositories for PRs from trusted contributors.

### 3-1. Create `Library`

1. Place the Unity project on the runner machine and open it in Unity.
2. Verify that `D:/.../MyProject/Library/PackageCache` has been created.

Do not place the project under `C:\Users\<username>\`. The runner service runs as `NETWORK SERVICE` by default and cannot read under a user profile folder.

### 3-2. Register the machine as a runner

1. In your Unity project repository, open `Settings -> Actions -> Runners -> New self-hosted runner`.
2. Select your machine's OS and architecture, and run the displayed commands in an elevated shell.
3. Run `config.cmd` to register the runner:
   - When prompted for additional labels, add `unity` at `Enter any additional labels`:

     ```text
     This runner will have the following labels: 'self-hosted', 'Windows', 'X64'
     Enter any additional labels (ex. label-1,label-2):
     ```

   - When prompted `run the runner as service?`, enter `Y`.
4. Registration is complete once the runner shows **Idle** on the Runners page. To start it manually instead, run `.\run.cmd`.

Actions used in this guide (such as `actions/checkout@v7`) and `github/codeql-action/upload-sarif@v4` (used by Shaderlyn's GitHub Action) run on Node.js 24, which requires runner version 2.327.1 or later. Runners auto-update by default; if you have disabled auto-updates, update the runner manually.

If runner registration fails, select **Remove runner** on `Settings -> Actions -> Runners`, run the displayed removal command, and register again.

### 3-3. Install GitHub CLI (`gh`) on the machine

Install GitHub CLI following the [GitHub CLI installation guide](https://github.com/cli/cli?ref_product=cli&ref_type=engagement&ref_style=text#installation).

After installing, restart the runner service: open `services.msc` and restart `GitHub Actions Runner (...)`.

---

## 4. Configuring the self-hosted runner workflow

### 4-1. Register a token

Because the CLI tool repository is private, `GITHUB_TOKEN` cannot download its releases. Create a token that can read the CLI repository, such as a fine-grained PAT:

1. Open `Profile > Settings > Developer Settings > Personal access tokens` and create a fine-grained PAT with `Contents: Read-only` access to the CLI repository.
2. In the Unity project repository, open `Settings > Secrets and variables > Actions > Secrets > New repository secret` and save it as `SHADERLYN_TOKEN`.

### 4-2. Workflow

Create `.github/workflows/shaders.yml` in the Unity project repository:

```yaml
name: Shaders

# Run on pull request events
on: pull_request

permissions:
  contents: read

jobs:
  analyze:
    # Run on the Windows runner labeled 'unity' from Section 3
    runs-on: [self-hosted, unity]

    defaults:
      run:
        shell: powershell

    env:
      SHADERLYN_REPOSITORY: your-org/my-shaderlyn
      # Pin the rules version to a release tag
      SHADERLYN_VERSION: v1.0.0-r1
      # Library created in Section 3-1
      UNITY_LIBRARY: D:\...\MyProject\Library

    steps:
      # Check out PR code
      - uses: actions/checkout@v7

      # Create a directory junction to the runner's Library folder
      - name: Link Library
        run: |
          if (Test-Path Library) { cmd /c rmdir Library }
          New-Item -ItemType Junction -Path Library -Target $env:UNITY_LIBRARY | Out-Null

      # Download the release zip from Section 2 and extract it to the temp folder
      - name: Download analyzer CLI
        env:
          GH_TOKEN: ${{ secrets.SHADERLYN_TOKEN }}
        run: |
          gh release download $env:SHADERLYN_VERSION `
            --repo $env:SHADERLYN_REPOSITORY `
            --pattern my-shaderlyn-win-x64.zip `
            --dir $env:RUNNER_TEMP `
            --clobber
          if ($LASTEXITCODE -ne 0) { exit 1 }
          Expand-Archive "$env:RUNNER_TEMP\my-shaderlyn-win-x64.zip" -DestinationPath $env:RUNNER_TEMP -Force

      # Run the CLI tool
      # Distinguish exit code 1 (diagnostics found) from 2 (tool failure)
      - name: Analyze shaders
        run: |
          & "$env:RUNNER_TEMP\my-shaderlyn.exe" Assets/Shaders --unity-project . --format github
          $code = $LASTEXITCODE

          switch ($code) {
            0       { Write-Output "No issues found." }
            1       { Write-Output "::error::Shader analysis found issues."; exit 1 }
            default { Write-Output "::error::Shaderlyn failed (exit code $code)."; exit 1 }
          }

      # Remove the junction
      - name: Unlink Library
        if: always()
        run: if (Test-Path Library) { cmd /c rmdir Library }
```

With `--format github`, diagnostics appear as inline annotations on the corresponding lines of the PR diff:

![Diagnostics displayed as inline annotations on a PR diff](../../images/format-github.png)

---

## 5. Using the cache on a self-hosted runner

This section stores the analysis cache directly on the self-hosted runner machine. Passing `--cache` reuses previous analysis results so shaders unchanged by a PR are skipped, speeding up subsequent runs.

The cache is keyed by file contents, including all included headers (such as headers under `Library/PackageCache`). Even if a PR modifies only a header, every shader that includes it is re-analyzed. Files with identical contents reuse cached results across different branches and PRs. For details on how caching works, see [CLI Usage: 7. Cache](cli-usage.md#7-cache).

### 5-1. Create a cache directory

Store the cache file **outside the runner's working directory**. `actions/checkout` cleans untracked files in the workspace on every run, which would wipe any cache stored inside it.

As with the Unity project in Section 3-1, avoid `C:\Users\<username>\`. Create a folder and grant write permission to the runner service (`NETWORK SERVICE`) from an elevated PowerShell prompt:

```powershell
New-Item -ItemType Directory D:\...\shaderlyn-cache
icacls D:\...\shaderlyn-cache /grant "NETWORK SERVICE:(OI)(CI)M"
```

### 5-2. Add `--cache` to the workflow

Make two small changes to the workflow from Section 4-2.

Add the cache directory to `env`:

```yaml
    env:
      SHADERLYN_REPOSITORY: your-org/my-shaderlyn
      SHADERLYN_VERSION: v1.0.0-r1
      UNITY_LIBRARY: D:\...\MyProject\Library
      # Folder created in Section 5-1
      SHADERLYN_CACHE_DIR: D:\...\shaderlyn-cache
```

Pass `--cache` to the analyzer command:

```yaml
      - name: Analyze shaders
        run: |
          & "$env:RUNNER_TEMP\my-shaderlyn.exe" Assets/Shaders --unity-project . --format github `
            --cache "$env:SHADERLYN_CACHE_DIR\$env:RUNNER_NAME.json"
          $code = $LASTEXITCODE

          switch ($code) {
            0       { Write-Output "No issues found." }
            1       { Write-Output "::error::Shader analysis found issues."; exit 1 }
            default { Write-Output "::error::Shaderlyn failed (exit code $code)."; exit 1 }
          }
```

Including `RUNNER_NAME` in the filename prevents concurrent jobs from clobbering each other's cache file if multiple runners are registered on the same machine. With a single runner, only one file is created.

### 5-3. Verify cache usage

Run twice with `--timings` and inspect stderr on the second run:

```
  Reused previous results: 118 / Analyzed: 2 / Recorded: 120
```

If nearly all files show as reused, the cache is working. You can remove `--timings` once verified.

### Notes on caching

- **Invalidation is automatic.** Updating `SHADERLYN_VERSION` or editing `.shaderlyn.yaml` triggers a full re-analysis. Updating Unity or packages under `Library/PackageCache` automatically re-analyzes shaders that include changed headers.
- **Cache read/write errors do not fail the job.** If the cache file is corrupted or unwritable, Shaderlyn logs a warning to stderr and analyzes everything from scratch. Because every run will take full time in that state, check logs for cache load/save errors.
- **If results look stale, delete the cache file.** The next run will re-analyze all files and rebuild it.
- **Caches are machine-specific.** Because absolute paths are recorded, copying a cache file to another machine will not work.

---

## Related

- [Writing Custom Rules](../custom-rules/tutorial.md) - building a CLI with custom rules
- [CLI Usage](cli-usage.md) - invocation, output formats, and options
- [TOOL0004](../rules/TOOL0004.md) - unresolved `#include` error
