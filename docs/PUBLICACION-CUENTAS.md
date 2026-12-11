# Publicación de OmegaSolver en repositorios externos — Guía paso a paso

Esta guía lista **todo lo que necesitas hacer manualmente** para publicar
OmegaSolver 5.1.1 en los repositorios de paquetes más usados. Los ficheros de
empaquetado ya existen en `packaging/`. Ordena los pasos por prioridad: lo más
impactante primero.

> Estado de esta sesión: GitHub ✓ (repo unificado, release v5.1.1, CI verde),
> Homebrew ✓ (fórmula en `Formula/`, instalable por URL), IndexNow ✓.
> Lo que queda requiere **crear cuentas** que solo tú puedes crear.

---

## 1. AUR (Arch User Repository) — ⚠️ registro suspendido por mantenimiento

AUR ha suspendido temporalmente la creación de cuentas. Vuelve a intentarlo
cuando reabra; el PKGBUILD ya está listo en `packaging/aur/PKGBUILD`.

**Pasos (cuando el registro reabra):**

1. Crea la cuenta en <https://aur.archlinux.org/register>
   (email + usuario + contraseña; necesitarás confirmar por email).
2. Genera una clave SSH si no tienes:
   ```bash
   ssh-keygen -t ed25519 -C "tu-email@example.com"
   cat ~/.ssh/id_ed25519.pub
   ```
3. En AUR → *My Account* → *SSH Public Key*, pega el contenido de la clave
   pública y guarda.
4. Clona (aún no existe el paquete: el primer push lo crea):
   ```bash
   git clone ssh://aur@aur.archlinux.org/omega-solver-bin.git
   cd omega-solver-bin          # dir vacío, es normal
   cp ../packaging/aur/PKGBUILD .
   # Obtén las sumas reales del tar.gz de la release:
   updpkgsums                    # o: makepkg -g >> PKGBUILD
   makepkg --printsrcinfo > .SRCINFO
   git add PKGBUILD .SRCINFO
   git commit -m "omega-solver-bin 5.1.1"
   git push
   ```
5. Los usuarios de Arch instalan con: `yay -S omega-solver-bin`
   (o `paru -S omega-solver-bin`).

**Reglas AUR que debes respetar:** actualizar `pkgver` en cada release,
mantener `.SRCINFO` sincronizado, nunca subir binarios al AUR (solo el
PKGBUILD; los binarios se descargan de la release de GitHub), responder a los
comentarios de los usuarios.

---

## 2. Flathub (la "tienda universal" de Linux)

1. Necesitas cuenta de GitHub y haber iniciado sesión en <https://flathub.org>.
2. Haz fork de <https://github.com/flathub/flathub>.
3. Clona tu fork:
   ```bash
   git clone https://github.com/TU-USUARIO/flathub.git
   cd flathub
   mkdir -p org.omegasolver.OmegaSolver
   cp /ruta/a/OmegaSolver/packaging/flatpak/org.omegasolver.OmegaSolver.yml \
      org.omegasolver.OmegaSolver/
   git add org.omegasolver.OmegaSolver
   git commit -m "Add OmegaSolver 5.1.1"
   git push
   ```
4. Abre un **Pull Request** contra `flathub/flathub`. El bot de Flathub
   compilará el manifest y un revisor humano lo aprobará (puede tardar días).
5. Nota: Flathub normalmente exige que la app sea gráfica (la GUI Avalonia la
   es) y que los metadatos de AppStream estén completos.

---

## 3. Fedora Copr (repositorio de la comunidad Fedora)

1. Crea una cuenta FAS en <https://accounts.fedoraproject.org/>.
2. Activa Copr en <https://copr.fedorainfracloud.org/>.
3. Opción fácil (web): *Create new project* → nombre `omegasolver` → en la
   pestaña *Builds* → *New build* → *From URLs* y pega la URL directa del
   `.rpm` fuente o del `.spec`. Copr lo compila para todas las arquitecturas.
4. Opción CLI:
   ```bash
   sudo dnf install copr-cli
   copr-cli create omegasolver --chroot fedora-rawhide-x86_64 --chroot fedora-41-x86_64
   copr-cli build omegasolver https://github.com/OMEGAALPHA10/OmegaSolver/releases/download/v5.1.1/omegasolver-5.1.1-1.src.rpm
   ```
5. Los usuarios instalan con:
   ```bash
   sudo dnf copr enable TU-USUARIO/omegasolver
   sudo dnf install omegasolver
   ```

---

## 4. PPA de Ubuntu (Launchpad)

Es el más laborioso. Necesitas: cuenta de Launchpad + clave GPG firmada.

1. Crea cuenta en <https://launchpad.net/>.
2. Genera y sube tu clave GPG:
   ```bash
   gpg --gen-key                      # Elige RSA 4096, tu nombre y email de Launchpad
   gpg --keyserver keyserver.ubuntu.com --send-keys TU-HUELLA
   ```
   En Launchpad → *OpenPGP keys* → pega la huella → recibirás un email cifrado
   → descífralo con `gpg --decrypt archivo.eml` y haz clic en el enlace de
   confirmación.
3. Firma el Code of Conduct de Ubuntu (Launchpad → *Codes of conduct*).
4. Crea el PPA: Launchpad → *Create a new PPA* → nombre `omegasolver`.
5. Prepara el paquete fuente (necesitas completar `packaging/debian/` con
   `changelog` firmado, `rules`, `copyright`):
   ```bash
   debuild -S -sa                     # genera .dsc + .changes + .tar.gz
   dput ppa:TU-USUARIO/omegasolver ../omegasolver_5.1.1-1_source.changes
   ```
6. Launchpad compila automáticamente para las versiones de Ubuntu que
   hayas activado en el PPA.
7. Los usuarios instalan con:
   ```bash
   sudo add-apt-repository ppa:TU-USUARIO/omegasolver
   sudo apt install omegasolver
   ```

---

## 5. MacPorts (macOS)

1. Cuenta en <https://github.com/> (ya la tienes).
2. Haz fork de <https://github.com/macports/macports-ports>.
3. Crea la carpeta del port:
   ```bash
   cd macports-ports
   mkdir -p sysutils/omega-solver
   cp /ruta/a/OmegaSolver/packaging/macports/Portfile sysutils/omega-solver/
   ```
4. Ajusta el `Portfile`: versión, `master_sites` (URL de la release de GitHub)
   y las sumas `checksums rmd160/sha256` reales.
5. Verifica localmente si tienes MacPorts:
   ```bash
   port lint omega-solver
   sudo port -d install omega-solver
   ```
6. Pull Request contra `macports/macports-ports` y espera al revisor.

---

## 6. Homebrew — YA HECHO ✓ (con opción de "core")

La fórmula ya vive en este repo (`Formula/omega-solver.rb`) y se instala por
URL, sin tap externo:

```bash
brew install --build-from-source \
  https://raw.githubusercontent.com/OMEGAALPHA10/OmegaSolver/main/Formula/omega-solver.rb
```

**Opcional (más visibilidad):** entrar en `homebrew-core`. Exige que la fórmula
se sirva desde un repositorio propio (puede ser este mismo), que tenga más de
30 días de antigüedad estable y 75+ estrellas/usuarios. Cuando cumplas los
requisitos: fork de `Homebrew/homebrew-core`, añade la fórmula a `Formula/`,
PR con `brew audit --strict`. Mientras tanto, la instalación por URL funciona
perfectamente.

---

## 7. Google Search Console + IndexNow — YA HECHO ✓

Hecho en esta sesión:

- `web/robots.txt` y `web/sitemap.xml` publicados.
- Clave IndexNow generada y publicada en la raíz de la web como
  `4b8c51ef-0612-434e-9e47-05f26efbc88b.txt`.
- URL enviada a IndexNow (Bing, Yandex, Seznam y el agregador que alimenta
  otros buscadores).

**Lo único que te queda a ti (Google no usa IndexNow):**

1. Ve a <https://search.google.com/search-console>.
2. Añade la propiedad → tipo **Dominio** (o prefijo de URL
   `https://omegaalpha10.github.io/OmegaSolver/`).
3. Verifica: GitHub Pages no permite subir ficheros HTML para verificación en
   el path del proyecto, así que usa el método **etiqueta meta**: Search
   Console te dará una etiqueta `<meta name="google-site-verification"
   content="...">`. Dímelo y la inserto en `web/index.html`, hago commit y
   pulsas *Verificar*.
4. Verificado → *Sitemaps* → envía:
   `https://omegaalpha10.github.io/OmegaSolver/sitemap.xml`
5. Para acelerar: *Inspección de URL* → pega la URL de la web → *Solicitar
   indexación*.

---

## Resumen: tu checklist

| Repositorio | Estado | Tu acción |
|---|---|---|
| GitHub repo + release v5.1.1 + CI | ✅ Hecho | — |
| Homebrew (fórmula por URL) | ✅ Hecho | — |
| IndexNow (Bing/Yandex) | ✅ Hecho | — |
| Google Search Console | ⏳ | Verificar propiedad + enviar sitemap (§7) |
| AUR | ⛔ Registro suspendido | Volver cuando reabra (§1) |
| Flathub | ⏳ | Fork + PR (§2) |
| Fedora Copr | ⏳ | Cuenta FAS + build (§3) |
| Ubuntu PPA | ⏳ | Cuenta + GPG + firma (§4) — el más largo |
| MacPorts | ⏳ | Fork + PR (§5) |
| homebrew-core | 📋 Futuro | Requisitos aún no cumplidos (§6) |
