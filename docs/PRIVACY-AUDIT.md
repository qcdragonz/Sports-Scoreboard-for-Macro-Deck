# Privacy and licensing audit

- No API keys, tokens, secrets or credentials are included.
- No personal profile JSON, device identifiers, private logs or local usernames are included.
- No personal local filesystem paths, home-directory paths or personal account names are included in
  release documentation. The `/tmp/...` values in build examples are generic command output paths.
- `screenshots/deck.png` and `screenshots/team-tile.png` were sanitized: the weather location and
  device name were permanently removed, image metadata was stripped, and the final images were
  re-opened and OCR-checked.
- The plugin does not bundle league, team, provider or mascot artwork.
- The five symbols (four sport icons plus the neutral Sports Center trophy) are original MIT-licensed
  artwork; see `docs/ASSET-LICENSES.md`.
- The current DLL embeds a build-machine project path in its debug directory, and the package includes
  `.pdb` files. This is build metadata, not a personal account name, but it should be removed from a
  future release package. Removing it now would require rebuilding and would change the verified
  package hash.
- Data remains subject to NHL, ESPN, MLB and OpenLigaDB terms; see `docs/DATA-SOURCES.md` and
  `THIRD-PARTY-NOTICES.md`.
- The plugin does not claim league or provider endorsement.
- MIT applies only to content the project is entitled to license.
