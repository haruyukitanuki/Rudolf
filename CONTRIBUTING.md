# Contributing to Rudolf

**English** | [日本語](./CONTRIBUTING.ja.md)

This repository holds the specification and the C# package under `dotnet/`.
The TypeScript package lives in the separate [`rudolf-ts`](https://github.com/haruyukitanuki/rudolf-ts) repository.

## Before you start

Read the [governance document](./docs/rudolf-governance.md) when you have time.
If you are short on time, these two sections are enough:

- [Specification proposals](./docs/rudolf-governance.md#specification-proposals)
- [Acceptable LLM-use](./docs/rudolf-governance.md#acceptable-llm-use)

The canonical specification is [`docs/rudolf-spec.md`](./docs/rudolf-spec.md).

## Issues first, pull requests later

### Start with an issue

Start with an issue.
Wait until the direction is accepted before opening a pull request.
Otherwise, a specification pull request can be rejected, and you risk losing the work.

### Specification changes

For specification changes, follow the proposal policy in [Specification proposals](./docs/rudolf-governance.md#specification-proposals), settle the details in the issue, and open the pull request once they are agreed.

Update the C# library in the same pull request to match the agreed specification change.

### Documentation changes

Documentation changes must include the paired Japanese file where one exists.

### Preparing a pull request

- Keep changes scoped.
- Do not run a formatter that rewrites the formatting of an entire file.
- In the pull request, describe what changed and why, and link the related issue.

### Signing commits

Signing commits is encouraged but not required.
A signed commit carries a cryptographic signature, so others can verify that it came from you and has not been changed since signing.
This protects attribution and helps maintainers trust the history they review.

## Local checks

For code changes, run these commands from `dotnet/`:

```
dotnet restore
dotnet build --configuration Release --no-restore
dotnet pack --configuration Release --no-build --output ./artifacts
```

CI runs the same build and pack commands.
If they pass, you should be ready to open a pull request.

## If you have Discord...

If you have a Discord account, we recommend joining our [Discord server](https://go.tanu.ch/tanuden-discord) for ease of discussion. This is entirely optional if you do not wish to, although responses may be slower.
