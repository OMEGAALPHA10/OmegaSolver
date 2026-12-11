# Guía de publicación de OmegaSolver 5.1.0 (Linux/macOS)

> Antes de nada: busca y reemplaza `OMEGAALPHA10` por tu usuario real en todos
> los ficheros de `packaging/`. Los `PONER_SHA256_DEL_RELEASE` se rellenan con
> `sha256sum <archivo>` después del primer release.

## Paso 0 — El origen de todo: GitHub Releases
El workflow `.github/workflows/linux-packages.yml` compila y publica
**AppImage + .deb + .rpm + tar.gz** automáticamente cuando haces push de un tag:
```
git init && git add . && git commit -m "OmegaSolver 5.1.0"
gh repo create OmegaSolver-HQ --public --source=. --push
git tag v5.1.0 && git push origin v5.1.0   # <- dispara el CI
```
Los paquetes quedan en https://github.com/OMEGAALPHA10/OmegaSolver-HQ/releases

## Canales Linux
| Canal | Qué hacer | ¿Necesita tu cuenta? |
|---|---|---|
| **AppImage** | Ya publicable: sale del CI. Subir además a appimage.github.io (PR) | Solo GitHub |
| **apt/.deb** | `sudo apt install ./omega-solver_5.1.0_amd64.deb`. Para repo APT propio: sube el .deb a GitHub Pages y publica `Packages` con `dpkg-scanpackages`. Repo oficial Debian = proceso de mantenedor (meses) | GitHub |
| **PPA (Ubuntu)** | cuenta Launchpad + GPG: `dput ppa:tuusuario/omegasolver` | Launchpad + GPG |
| **DNF/.rpm** | Fedora **Copr**: `copr-cli build` con el .rpm (cuenta Fedora freeipa) | Cuenta Copr |
| **pacman (AUR)** | `git clone ssh://aur@aur.archlinux.org/omega-solver-bin.git`, copia `packaging/aur/PKGBUILD`, `mksrcinfo`, `git push` (necesita clave SSH en tu cuenta AUR) | Cuenta AUR + SSH |
| **Flatpak (Flathub)** | fork de `flathub/flathub`, añade `packaging/flatpak/org.omegasolver.OmegaSolver.yml`, PR | GitHub (PR a Flathub) |

## Canales macOS
| Canal | Qué hacer | ¿Cuenta? |
|---|---|---|
| **Homebrew (tap propio — INMEDIATO)** | Crea repo `homebrew-omegasolver` con `Formula/omega-solver.rb` (está en packaging/homebrew/). Luego cualquiera instala: `brew tap OMEGAALPHA10/omegasolver && brew install omega-solver` | GitHub |
| **homebrew-core** | PR a Homebrew/brew (exige popularidad; el tap propio vale hoy) | GitHub |
| **MacPorts** | Fork de `macports/macports-ports`, añade `sysutils/omega-solver/Portfile`, PR (o ticket en trac.macports.org) | GitHub |

## Lo que NO se puede automatizar desde aquí (y por qué)
- AUR: requiere clave SSH de TU cuenta AUR (no tengo credenciales).
- Flathub / homebrew-core / MacPorts: requieren PR desde TU cuenta.
- Repos oficiales Debian/Fedora: son procesos de mantenedor humano.
- PPA: requiere GPG personal.
Todo lo demas (ficheros, CI, paquetes) esta PREPARADO en packaging/.
