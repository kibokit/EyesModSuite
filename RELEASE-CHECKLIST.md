# Public release checklist

- [ ] Review license choice and third-party rights.
- [ ] Build source package on Windows with `-BuildOnly`; verify no game files changed.
- [ ] Run `build-release.ps1`; inspect the Windows ZIP for only project DLLs/executables and source/docs.
- [ ] Verify ZIP SHA-256 against its `.sha256` file.
- [ ] Test Windows ZIP on a fresh game copy with no `csc.exe` required by the prebuilt path.
- [ ] Test source and binary installations, backup/rollback, invalid path, running game, failed download, checksum mismatch, and missing files.
- [ ] Complete TESTING.md against the packaged version.
- [ ] Verify UI at different resolutions; capture current screenshots without personal information.
- [ ] Verify GitHub README links, dependency notes and release assets; do not upload the original game or patched copies.
- [ ] Publish as pre-release until the clean-install and regression tests pass.
