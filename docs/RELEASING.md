# Publishing a preview (maintainers only)

This workflow publishes an **explicitly authorized** preview when a new version tag is pushed. Do not create or move a tag until the exact candidate has passed its review and test gates. A NuGet release is immutable by package ID/version. Never retry blindly after an ambiguous or partial push.

## Before the release

1. Verify the approved MIT license, package identity and exact prerelease version in the project. Confirm the identifier and version are available on NuGet.org.
2. Merge only the exact reviewed source after the required CI is green. Validate the final main tree and its version.
3. Verify GitHub Actions is available and has included runner capacity. No spending increase is authorized by this project.
4. Configure a GitHub repository secret named `NUGET_API_KEY` with a scoped, non-expired NuGet API key allowed to push the exact package. The value belongs only in GitHub Secrets; do not put it in code, README, command arguments, artifacts or logs.
5. Review a local package: `dotnet pack src/NkkinSoft.Charts -c Release -o artifacts` then `python3 scripts/verify_package.py artifacts` and `python3 scripts/check_readme_examples.py artifacts`.

Create a **new** tag exactly matching the approved main version (for example `v0.1.0-preview.2`) on the validated main HEAD. This triggers the preview release workflow; no branch push, pull request, arbitrary dispatch, non-preview tag or moved tag may publish.

## Release workflow

The tag guard compares the tag's peeled commit, event commit, checked-out HEAD, and the fetched remote main tip, verifies repository/package identity and project version/license. Actions are SHA-pinned to their official releases and execute on a versioned GitHub-hosted Ubuntu runner with read-only repository permissions. The full verification suite runs on both pinned SDKs; the actual built nupkg and snupkg are validated including source commit, package metadata, license, icon, README and target groups. README examples then restore the exact local package and run on both runtimes.

Only after these steps succeed does the secret become available as an environment variable to the publishing step. NuGet 7.6+ reads the key without passing it as an argument. The primary package and matching portable symbols are submitted by the NuGet CLI. Duplicate skipping is deliberately disabled.

## Verify publication

Inspect the exact Actions run's step results. Check the version on NuGet.org and, after indexing, download the specific published nupkg from NuGet's flat-container API to verify its identity, version, README/icon/license and repository commit.

Any duplicate response, partial symbol upload, network interruption or unclear result requires checking what NuGet actually accepted. Do not move tags, delete packages, re-upload the same version with different contents, or retry blindly. If a corrected package must be published, use a new authorized version and exact tested tag.

The source repository's visibility is independent of the license and package publication. Publishing symbols does not make the private GitHub repository public.
