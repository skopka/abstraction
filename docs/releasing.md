# Releasing Skopka.Abstraction

## NuGet Trusted Publishing

Configure the GitHub Actions environment `release` for version tags and restrict
who can publish. In the NuGet.org account `Skopka`, create a GitHub Trusted
Publishing policy for repository owner `skopka`, repository `abstraction`,
workflow `release.yml` and environment `release`. Select the owner of the
packages, scope the policy to `Skopka.Abstraction*` and verify all IDs are owned by the publisher.
Before the first coordinated release, arrange publication rights for each new ID.
An existing-versions-only policy cannot bootstrap new package IDs. See [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing).

Push a stable annotated `vX.Y.Z` tag on a verified commit reachable from
`main`. The [release workflow](../.github/workflows/release.yml) validates
the version, tests the solution and checks 19 packages and 18 symbol
packages. Only the NuGet job can request a GitHub OIDC token. It exchanges
that token for a short-lived key using `NuGet/login`. No repository API key
is required. The GitHub release job attaches the same artifacts once all
package versions are available on NuGet.org.

If authentication fails before the first upload, correct the policy and
re-run the failed jobs for the same tag. If any package was published,
check all IDs and symbols before preparing a new patch version.
Never move a published tag or overwrite a package.

## Release documentation checklist

The existing [release workflow](../.github/workflows/release.yml) defines package publication. For documentation synchronization, follow [AGENTS.md](../AGENTS.md#products-documentation-synchronization) and the canonical [Products workflow](https://git.skopka.ru/skopka/products/src/branch/main/docs/documentation-workflow.md): prepare consumer-facing documentation before release; verify the GitHub tag and every NuGet package before updating the Products pin; build, deploy and verify the site; and report any remaining publication or deployment stage.

## Publish the Products update immediately

The owner has authorized this documentation publication step. Unless the user
explicitly asks for drafts/local changes or no publication, finish a verified
public documentation update in the same task:

1. Confirm the documented Git tag/full SHA and the complete coordinated NuGet
   package set are available. Update the affected Products source pin, RU/EN
   pages, examples and navigation; build and review them according to the
   [canonical Products workflow](https://git.skopka.ru/skopka/products/src/branch/main/docs/documentation-workflow.md).
2. In the `products` repository, inspect the working tree and fetch remote `main`
   and tags. Preserve unrelated edits and drafts. Commit and push only reviewed,
   release-ready documentation changes; do not stage everything, reset or stash
   someone else's work. Ensure the tagged commit contains no unfinished work.
3. Select an unused stable `vX.Y.Z` greater than both the published version in
   `https://products.skopka.ru/release.json` and existing stable Products tags
   (compare semantic versions, not strings). Site versions are independent of
   package versions. Create an annotated tag on the exact reviewed Products
   commit and push it to `products`, not to this library or `build-projects`.
4. Wait for the Products release workflow to succeed and for the public
   `/release.json` to match both the site tag and full Products commit SHA.
   The tag triggers build and deployment directly; no infra version bump or
   scheduled infrastructure reconciliation is needed.
5. Verify the affected public RU/EN overview, guide chapters and API pages,
   including README/NuGet links. Report the package version/tag/SHA, Products
   tag/SHA, workflow result and live URLs. A queued or failed deployment is not
   complete: diagnose it and report any concrete blocker rather than promising
   an unspecified later publication.

Never move, delete or reuse an existing tag for changed content. A transient
failure may be retried using the same unchanged tag; corrected content requires
another higher site version. This instruction does not authorize new library or
NuGet releases. Do not create an empty Products release for instructions-only
changes or an update with no published documentation changes.

## Feedback and Notifications

Run the [local candidate checks](../documentation/Feedback-Notifications.md) first.
Feedback.Web includes the React adapter. The workflow also attaches a standalone npm tarball to GitHub Releases.
Review the tarball with `npm pack --dry-run` inside `web/feedback`.
The release allowlist deliberately names each project and puts the meta-package last.
The mobile adapter targets the .NET 10 reference assembly, device UI tests require a MAUI host.
