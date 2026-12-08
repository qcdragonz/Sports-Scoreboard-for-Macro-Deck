# Privacy and licensing audit

- No API keys, tokens, secrets or credentials are included.
- No personal profile JSON, device identifiers, private logs or local usernames are included.
- No personal local filesystem paths, home-directory paths or personal account names are included in
  release documentation. The `/tmp/...` values in build examples are generic command output paths.
- The refreshed gallery was sanitized for both clients. The Android and Web Client deck crops exclude
  the personal weather location and the device name. Every replacement PNG was
  re-encoded without metadata, and each final image was re-opened and OCR-checked. The dialog,
  Game Center and source-panel captures contain only provider, team, score, timestamp and interface
  data.
- The Web Client session details are not published: no browser profile, account name, pairing code,
  LAN address, QR code or host Network-panel content appears in any screenshot or document. The Web
  Client was reached over loopback, and the captures crop away the personal weather, device, email and
  music tiles.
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
