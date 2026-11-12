# Skopka.Abstraction documentation guidance

## Products documentation synchronization

For consumer-visible API, options, defaults, contracts, package, security, or migration changes, update this repository's README, relevant docs and XML comments, and the Russian and English Products overviews, guides and working examples in the same work before release. If a change is purely internal, explicitly state why it has no documentation impact. Follow the canonical [Products documentation workflow](https://git.skopka.ru/skopka/products/src/branch/main/docs/documentation-workflow.md).

After the GitHub tag and all NuGet packages are published, verify them and update this family's released tag and full commit SHA in Products `scripts/fetch-sources.sh`; never pin moving `main` or present an unreleased feature as available. Review Products `README.md`, `abstraction/index.md`, `en/abstraction/index.md`, `guides/ru/abstraction.md` and its subpages, `guides/en/abstraction.md` and its subpages, `api-index/abstraction/index.md`, and navigation as needed. Run `sh scripts/build.sh` in Products to regenerate API only through DocFX and build the site; compile working examples against the supported release.

After deployment, verify the live Russian and English overview, guide and API pages at https://products.skopka.ru, including GitHub README and NuGet links and access without Basic Auth. Report the package version, tag and full SHA, Products commit, and verified URLs. If publication or deployment has not happened, report the remaining stage rather than claiming documentation is complete. Complete site publication under the standing documentation authorization below; library/NuGet release authorization remains separate.

## Immediate Products publication

The owner has authorized publication of reviewed documentation updates: after
updating and verifying the public Products documentation for released packages,
commit and push the scoped changes in `products`, create and push a new annotated
stable `vX.Y.Z` tag there, and verify the deployment in the same task. Follow
[the site release checklist](docs/releasing.md#publish-the-products-update-immediately)
and the canonical Products workflow. Do not stop at a local build or postpone the
tag to another task. Honor an explicit draft-only or no-publication request.
This standing instruction covers the documentation site only; it does not
authorize a library/NuGet release. Instructions-only changes that do not affect
published pages require no empty site release.
