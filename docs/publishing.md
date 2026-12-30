# Opening the repository to contributors

1. Review the tracked tree and full history, including commit email addresses, for private material and credentials. Rotate any exposed secrets before sharing. Verify authorship and redistribution rights for code, artwork and vendored tools.
2. Create an empty GitHub repository under the intended owner. Add its URL as the origin remote, push the reviewed main branch and set main as the default branch. Check visibility before inviting contributors.
3. Enable Issues and private vulnerability reporting. Verify the reporting path in [SECURITY.md](../SECURITY.md) from a contributor account or provide a monitored private contact.
4. Enable Actions with read-only defaults. Check the Windows, Android and Studio jobs on a test pull request from a fork before making checks required. Protect main against force pushes and require pull requests for changes.
5. Make the reviewed repository public when ready. Verify anonymous cloning, setup links and issue forms. Label small, well-scoped tasks as good first issues and include acceptance criteria.

## Binary releases

Keep development artifacts separate from published releases. Complete the [third-party review](../THIRD_PARTY_NOTICES.md), including transitive licenses, model terms, notices and corresponding source obligations. Test installation, camera output, OBS and removal on a clean system using the [build guide](build-from-source.md). Tag the exact source revision and provide checksums. Keep signing keys outside the repository and fork workflows.
