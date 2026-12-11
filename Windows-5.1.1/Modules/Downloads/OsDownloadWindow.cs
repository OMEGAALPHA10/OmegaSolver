using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using OmegaSolver.Core;
using OmegaSolver.UI;
using Path = System.Windows.Shapes.Path;

namespace OmegaSolver.Modules.Downloads;

/// <summary>Selector de descargas de sistemas operativos: paginas oficiales, distribuciones Linux, builds de comunidad y herramientas de USB.</summary>
public static class OsDownloadWindow
{
    private sealed class Entry
    {
        public string Name { get; init; } = "";
        public string Publisher { get; init; } = "";
        public string Version { get; init; } = "";
        public string Group { get; init; } = "";
        public string BadgeKey { get; init; } = "";
        public string DescKey { get; init; } = "";
        public string ReqKey { get; init; } = "";
        public string DescEs { get; init; } = "";
        public string DescEn { get; init; } = "";
        public string DescPt { get; init; } = "";
        public string ReqEs { get; init; } = "";
        public string ReqEn { get; init; } = "";
        public string ReqPt { get; init; } = "";
        public string Size { get; init; } = "";
        public string LicKey { get; init; } = "";
        public string HowKey { get; init; } = "";
        public string Guide { get; init; } = "";
        public string Url { get; init; } = "";
        public string DownloadUrl { get; init; } = "";
        public string FileName { get; init; } = "";
        public string Icon { get; init; } = "";
        public bool Warn { get; init; }
    }

    private static readonly Entry[] Entries =
    {
        new()
        {
            Name = "Windows 11", Publisher = "Microsoft", Version = "24H2 / 25H2",
            Group = "windows", BadgeKey = "Os_Badge_Official", DescKey = "Os_Win11_D",
            ReqKey = "Os_Win11_Req", Size = "≈ 6.5 GB", LicKey = "Os_Lic_Proprietary",
            HowKey = "Os_How_Official", Url = "https://www.microsoft.com/software-download/windows11",
            Icon = "windows"
        },
        new()
        {
            Name = "Windows 10", Publisher = "Microsoft", Version = "22H2",
            Group = "windows", BadgeKey = "Os_Badge_Official", DescKey = "Os_Win10_D",
            ReqKey = "Os_Win10_Req", Size = "≈ 5.8 GB", LicKey = "Os_Lic_Proprietary",
            HowKey = "Os_How_Official", Url = "https://www.microsoft.com/software-download/windows10",
            Icon = "windows"
        },
        new()
        {
            Name = "Windows 11 Enterprise", Publisher = "Microsoft", Version = "Evaluación 90 días",
            Group = "windows", BadgeKey = "Os_Badge_Official", Size = "≈ 6.2 GB",
            LicKey = "Os_Lic_Eval", HowKey = "Os_How_Official",
            DescEs = "Edición empresarial de prueba que Microsoft publica en su centro de evaluación. Ideal para probar Windows 11 completo sin licencia.",
            DescEn = "Enterprise trial build published by Microsoft in its Evaluation Center. Ideal to test the full Windows 11 without a license.",
            DescPt = "Edição empresarial de teste publicada pela Microsoft em sua Central de Avaliação. Ideal para testar o Windows 11 completo sem licença.",
            ReqEs = "PC con 64 bits, 4 GB de RAM, 64 GB de disco y TPM 2.0.",
            ReqEn = "64-bit PC, 4 GB RAM, 64 GB disk and TPM 2.0.",
            ReqPt = "PC 64 bits, 4 GB de RAM, 64 GB de disco e TPM 2.0.",
            Url = "https://www.microsoft.com/en-us/evalcenter/download-windows-11-enterprise",
            Icon = "windows"
        },
        new()
        {
            Name = "Windows 10 Enterprise LTSC", Publisher = "Microsoft", Version = "Evaluación 90 días",
            Group = "windows", BadgeKey = "Os_Badge_Official", Size = "≈ 5.8 GB",
            LicKey = "Os_Lic_Eval", HowKey = "Os_How_Official",
            DescEs = "Versión de soporte extendido sin apps de la Store, pensada para equipos de bajo consumo y estabilidad a largo plazo.",
            DescEn = "Long-term servicing build without Store apps, aimed at low-consumption machines and long-term stability.",
            DescPt = "Versão de suporte estendido sem apps da Store, voltada para máquinas de baixo consumo e estabilidade a longo prazo.",
            ReqEs = "PC con 64 bits, 2 GB de RAM y 32 GB de disco.",
            ReqEn = "64-bit PC, 2 GB RAM and 32 GB disk.",
            ReqPt = "PC 64 bits, 2 GB de RAM e 32 GB de disco.",
            Url = "https://www.microsoft.com/en-us/evalcenter/download-windows-10-enterprise",
            Icon = "windows"
        },
        new()
        {
            Name = "Windows Server 2025", Publisher = "Microsoft", Version = "Evaluación 180 días",
            Group = "windows", BadgeKey = "Os_Badge_Official", Size = "≈ 6 GB",
            LicKey = "Os_Lic_Eval", HowKey = "Os_How_Official",
            DescEs = "Servidor de Microsoft para equipos dedicados, laboratorios o NAS caseros. La evaluación dura 180 días.",
            DescEn = "Microsoft's server edition for dedicated machines, home labs or DIY NAS. The evaluation lasts 180 days.",
            DescPt = "Edição servidor da Microsoft para máquinas dedicadas, laboratórios ou NAS caseiro. A avaliação dura 180 dias.",
            ReqEs = "PC con 64 bits, 2 GB de RAM (sin GUI: 512 MB) y 32 GB de disco.",
            ReqEn = "64-bit PC, 2 GB RAM (512 MB without GUI) and 32 GB disk.",
            ReqPt = "PC 64 bits, 2 GB de RAM (512 MB sem GUI) e 32 GB de disco.",
            Url = "https://www.microsoft.com/en-us/evalcenter/download-windows-server-2025",
            Icon = "windows"
        },

        new()
        {
            Name = "Ubuntu 24.04 LTS", Publisher = "Canonical", Version = "Noble Numbat",
            Group = "linux", BadgeKey = "Os_Badge_Official", DescKey = "Os_Ubuntu_D",
            ReqKey = "Os_Ubuntu_Req", Size = "≈ 6.0 GB", LicKey = "Os_Lic_Free",
            HowKey = "Os_How_Official", Url = "https://ubuntu.com/download/desktop",
            DownloadUrl = "https://releases.ubuntu.com/24.04/ubuntu-24.04.5.1-desktop-amd64.iso",
            FileName = "ubuntu-24.04.5.1-desktop-amd64.iso", Icon = "ubuntu"
        },
        new()
        {
            Name = "Linux Mint 22.3", Publisher = "Linux Mint", Version = "Cinnamon",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 2.9 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Distribución basada en Ubuntu con escritorio Cinnamon. Muy amigable para quien viene de Windows.",
            DescEn = "Ubuntu-based distribution with the Cinnamon desktop. Very friendly for people coming from Windows.",
            DescPt = "Distribuição baseada em Ubuntu com ambiente Cinnamon. Muito amigável para quem vem do Windows.",
            ReqEs = "PC con 64 bits, 2 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 2 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 2 GB de RAM e 20 GB de disco.",
            Url = "https://linuxmint.com/download.php",
            DownloadUrl = "https://mirrors.edge.kernel.org/linuxmint/stable/22.3/linuxmint-22.3-cinnamon-64bit.iso",
            FileName = "linuxmint-22.3-cinnamon-64bit.iso", Icon = "mint"
        },
        new()
        {
            Name = "Debian 13.8", Publisher = "Debian Project", Version = "Trixie · netinst",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 700 MB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Instalador ligero de Debian: descarga solo lo necesario durante la instalación. Base de muchas otras distribuciones.",
            DescEn = "Lightweight Debian installer: only fetches what is needed during setup. The base of many other distributions.",
            DescPt = "Instalador leve do Debian: baixa apenas o necessário durante a instalação. Base de muitas outras distribuições.",
            ReqEs = "PC con 64 bits, 1 GB de RAM y 10 GB de disco.",
            ReqEn = "64-bit PC, 1 GB RAM and 10 GB disk.",
            ReqPt = "PC 64 bits, 1 GB de RAM e 10 GB de disco.",
            Url = "https://www.debian.org/download",
            DownloadUrl = "https://cdimage.debian.org/debian-cd/current/amd64/iso-cd/debian-13.8.0-amd64-netinst.iso",
            FileName = "debian-13.8.0-amd64-netinst.iso", Icon = "debian"
        },
        new()
        {
            Name = "Arch Linux", Publisher = "Arch Linux", Version = "Rolling release",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 1.2 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Distribución rodante minimalista: instalas y eliges cada componente a mano. Requiere manejo de terminal.",
            DescEn = "Minimal rolling distribution: you install and pick every component by hand. Requires terminal knowledge.",
            DescPt = "Distribuição rolling minimalista: você instala e escolhe cada componente manualmente. Exige conhecimento de terminal.",
            ReqEs = "PC con 64 bits, 512 MB de RAM y 2 GB de disco.",
            ReqEn = "64-bit PC, 512 MB RAM and 2 GB disk.",
            ReqPt = "PC 64 bits, 512 MB de RAM e 2 GB de disco.",
            Url = "https://archlinux.org/download/",
            DownloadUrl = "https://fastly.mirror.pkgbuild.com/iso/2026.11.01/archlinux-2026.11.01-x86_64.iso",
            FileName = "archlinux-2026.11.01-x86_64.iso", Icon = "arch"
        },
        new()
        {
            Name = "Fedora Workstation 45", Publisher = "Fedora", Version = "GNOME",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 2.4 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Distribución de vanguardia con GNOME, base de desarrollo de Red Hat. Tecnología muy actual.",
            DescEn = "Cutting-edge GNOME distribution, Red Hat's development base. Very current technology.",
            DescPt = "Distribuição de vanguarda com GNOME, base de desenvolvimento da Red Hat. Tecnologia muito atual.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 20 GB de disco.",
            Url = "https://fedoraproject.org/workstation/download/", Icon = "fedora"
        },
        new()
        {
            Name = "Pop!_OS 24.04", Publisher = "System76", Version = "COSMIC",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 3.1 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Distribución basada en Ubuntu pensada para desarrollo y juegos, con escritorio COSMIC propio de System76.",
            DescEn = "Ubuntu-based distribution aimed at development and gaming, with System76's own COSMIC desktop.",
            DescPt = "Distribuição baseada em Ubuntu voltada para desenvolvimento e jogos, com o desktop COSMIC da System76.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 20 GB de disco.",
            Url = "https://pop.system76.com/", Icon = "pop"
        },
        new()
        {
            Name = "Zorin OS 18", Publisher = "Zorin Group", Version = "Core",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 3.5 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Pensada para migrantes de Windows: menús casi idénticos y compatibilidad con apps de Windows vía Bottles/Wine.",
            DescEn = "Made for Windows migrants: near-identical menus and Windows app support via Bottles/Wine.",
            DescPt = "Feita para quem migra do Windows: menus quase idênticos e suporte a apps do Windows via Bottles/Wine.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 20 GB de disco.",
            Url = "https://zorin.com/os/download/", Icon = "zorin"
        },
        new()
        {
            Name = "Manjaro KDE", Publisher = "Manjaro", Version = "Plasma",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 3.6 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Arch Linux hecho amigable: instalador gráfico, hardware reciente y el escritorio KDE Plasma.",
            DescEn = "Arch Linux made friendly: graphical installer, recent hardware and the KDE Plasma desktop.",
            DescPt = "Arch Linux tornado amigável: instalador gráfico, hardware recente e o desktop KDE Plasma.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 30 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 30 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 30 GB de disco.",
            Url = "https://manjaro.org/products/download/x86", Icon = "manjaro"
        },
        new()
        {
            Name = "Kali Linux 2026.3", Publisher = "Offensive Security", Version = "Installer",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 4.4 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Distribución con herramientas de auditoría y seguridad informática. Se instala en una máquina o en USB live.",
            DescEn = "Distribution bundling security-audit tools. Install it on a machine or run it from a live USB.",
            DescPt = "Distribuição com ferramentas de auditoria e segurança da informação. Instale na máquina ou rode via USB live.",
            ReqEs = "PC con 64 bits, 2 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 2 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 2 GB de RAM e 20 GB de disco.",
            Url = "https://www.kali.org/get-kali/",
            DownloadUrl = "https://cdimage.kali.org/current/kali-linux-2026.3-installer-amd64.iso",
            FileName = "kali-linux-2026.3-installer-amd64.iso", Icon = "kali"
        },
        new()
        {
            Name = "openSUSE Leap 16.1", Publisher = "SUSE", Version = "GNOME / KDE",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 4.0 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Versión estable empresarial con YaST para configurar todo el sistema desde una sola herramienta.",
            DescEn = "Stable enterprise release with YaST to configure the whole system from one tool.",
            DescPt = "Versão estável empresarial com YaST para configurar todo o sistema em uma só ferramenta.",
            ReqEs = "PC con 64 bits, 2 GB de RAM y 40 GB de disco.",
            ReqEn = "64-bit PC, 2 GB RAM and 40 GB disk.",
            ReqPt = "PC 64 bits, 2 GB de RAM e 40 GB de disco.",
            Url = "https://get.opensuse.org/leap/", Icon = "suse"
        },
        new()
        {
            Name = "EndeavourOS", Publisher = "EndeavourOS", Version = "Mercury",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 2.5 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Arch Linux con instalador gráfico y comunidad activa: casi la experiencia Arch sin pelear con la terminal.",
            DescEn = "Arch Linux with a graphical installer and a lively community: almost the Arch experience without fighting the terminal.",
            DescPt = "Arch Linux com instalador gráfico e comunidade ativa: quase a experiência Arch sem brigar com o terminal.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 20 GB de disco.",
            Url = "https://endeavouros.com/latest-release/", Icon = "endeavour"
        },
        new()
        {
            Name = "MX Linux 23", Publisher = "MX Community", Version = "Xfce",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 2.3 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Basada en Debian, ligera y muy popular para revivir portátiles viejos. Herramientas propias muy útiles.",
            DescEn = "Debian-based, lightweight and very popular to revive old laptops. Handy built-in tools.",
            DescPt = "Baseada em Debian, leve e muito popular para reviver notebooks antigos. Ferramentas próprias úteis.",
            ReqEs = "PC con 64 bits, 1 GB de RAM y 15 GB de disco.",
            ReqEn = "64-bit PC, 1 GB RAM and 15 GB disk.",
            ReqPt = "PC 64 bits, 1 GB de RAM e 15 GB de disco.",
            Url = "https://mxlinux.org/download-links/", Icon = "mx"
        },
        new()
        {
            Name = "Tails 7", Publisher = "Tails Project", Version = "Tor integrado",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 1.5 GB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Distribución enfocada en privacidad: todo el tráfico pasa por Tor y no deja rastro en el equipo. Arranca desde USB.",
            DescEn = "Privacy-focused distribution: all traffic goes through Tor and leaves no trace on the computer. Boots from USB.",
            DescPt = "Distribuição focada em privacidade: todo o tráfego passa pelo Tor e não deixa rastro no computador. Inicia pelo USB.",
            ReqEs = "PC con 64 bits, 2 GB de RAM y un USB de 8 GB.",
            ReqEn = "64-bit PC, 2 GB RAM and an 8 GB USB drive.",
            ReqPt = "PC 64 bits, 2 GB de RAM e um USB de 8 GB.",
            Url = "https://tails.net/install/index.en.html", Icon = "suse"
        },
        new()
        {
            Name = "Rocky Linux 10.1", Publisher = "Rocky Enterprise Software Foundation", Version = "Blue Onyx",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 12 GB (DVD)",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Sucesora comunitaria de CentOS, compatible binario con RHEL 10. Ideal para servidores y entornos empresariales.",
            DescEn = "Community successor to CentOS, binary-compatible with RHEL 10. Great for servers and enterprise environments.",
            DescPt = "Sucessora comunitária do CentOS, compatível em binário com RHEL 10. Ideal para servidores e ambientes empresariais.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 20 GB de disco.",
            Url = "https://rockylinux.org/download", Icon = "suse"
        },
        new()
        {
            Name = "AlmaLinux 10.1", Publisher = "AlmaLinux OS Foundation", Version = "Heliotrope",
            Group = "linux", BadgeKey = "Os_Badge_Official", Size = "≈ 12 GB (DVD)",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Official",
            DescEs = "Alternativa gratuita a RHEL mantenida por la comunidad, con soporte hasta 2030. Muy usada en servidores.",
            DescEn = "Free community RHEL alternative with support through 2030. Widely used on servers.",
            DescPt = "Alternativa gratuita ao RHEL mantida pela comunidade, com suporte até 2030. Muito usada em servidores.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 20 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 20 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 20 GB de disco.",
            Url = "https://almalinux.org/get-almalinux/", Icon = "suse"
        },

        new()
        {
            Name = "Show OS 3.2 PRO", Publisher = "SFDX Show", Version = "25H2 · build comunitaria",
            Group = "community", BadgeKey = "Os_Badge_Community", DescKey = "Os_Show_D",
            ReqKey = "Os_Show_Req", Size = "≈ 4–5 GB", LicKey = "Os_Lic_Modded",
            HowKey = "Os_How_Community", Url = "https://www.youtube.com/@sfdxshow",
            Icon = "show", Warn = true
        },
        new()
        {
            Name = "TomexOS 11", Publisher = "Tomex", Version = "25H2 · build comunitaria",
            Group = "community", BadgeKey = "Os_Badge_Community", Size = "≈ 5–6 GB",
            LicKey = "Os_Lic_Modded", HowKey = "Os_How_Community",
            DescEs = "ISO modificada de Windows 11 publicada por su creador. Incluye ajustes y apps preinstaladas; instalar bajo tu cuenta y riesgo.",
            DescEn = "Modified Windows 11 ISO published by its creator. Bundles tweaks and preinstalled apps; install at your own risk.",
            DescPt = "ISO modificada do Windows 11 publicada pelo criador. Traz ajustes e apps pré-instaladas; instale por sua conta e risco.",
            ReqEs = "PC con 64 bits, 4 GB de RAM y 64 GB de disco.",
            ReqEn = "64-bit PC, 4 GB RAM and 64 GB disk.",
            ReqPt = "PC 64 bits, 4 GB de RAM e 64 GB de disco.",
            Url = "https://tomexos.pages.dev/", Icon = "show", Warn = true
        },

        new()
        {
            Name = "Rufus", Publisher = "Rufus", Version = "4.16",
            Group = "tools", BadgeKey = "Os_Badge_Tool", DescKey = "Os_Rufus_D",
            ReqKey = "Os_Rufus_Req", Size = "≈ 1.5 MB", LicKey = "Os_Lic_Free",
            HowKey = "Os_How_Tool", Guide = "Rufus", Url = "https://rufus.ie/",
            DownloadUrl = "https://github.com/pbatard/rufus/releases/download/v4.16/rufus-4.16.exe",
            FileName = "rufus-4.16.exe", Icon = "rufus"
        },
        new()
        {
            Name = "Ventoy", Publisher = "Ventoy", Version = "1.1.18",
            Group = "tools", BadgeKey = "Os_Badge_Tool", DescKey = "Os_Ventoy_D",
            ReqKey = "Os_Ventoy_Req", Size = "≈ 70 MB", LicKey = "Os_Lic_Free",
            HowKey = "Os_How_Tool", Guide = "Ventoy", Url = "https://www.ventoy.net/en/download.html",
            DownloadUrl = "https://github.com/ventoy/Ventoy/releases/download/v1.1.18/ventoy-1.1.18-windows.zip",
            FileName = "ventoy-1.1.18-windows.zip", Icon = "ventoy"
        },
        new()
        {
            Name = "balenaEtcher", Publisher = "Balena", Version = "2.1.9",
            Group = "tools", BadgeKey = "Os_Badge_Tool", Size = "≈ 150 MB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Tool", Guide = "Etcher",
            DescEs = "Graba ISOs a USB con tres clics y verifica cada escritura. Muy simple para principiantes.",
            DescEn = "Burns ISOs to USB in three clicks and verifies every write. Very simple for beginners.",
            DescPt = "Grava ISOs em USB com três cliques e verifica cada gravação. Muito simples para iniciantes.",
            ReqEs = "Windows 10 u 11 y un USB de 8 GB o más.",
            ReqEn = "Windows 10 or 11 and an 8 GB USB drive or larger.",
            ReqPt = "Windows 10 ou 11 e um USB de 8 GB ou mais.",
            Url = "https://etcher.balena.io/",
            DownloadUrl = "https://github.com/balena-io/etcher/releases/download/v2.1.9/balenaEtcher-2.1.9.Setup.exe",
            FileName = "balenaEtcher-2.1.9.Setup.exe", Icon = "etcher"
        },
        new()
        {
            Name = "Win32 Disk Imager", Publisher = "ImageWriter Developers", Version = "1.0",
            Group = "tools", BadgeKey = "Os_Badge_Tool", Size = "≈ 12 MB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Tool", Guide = "Etcher",
            DescEs = "Clásico grabador de imágenes a USB o tarjeta SD. También permite crear una imagen de respaldo del USB completo.",
            DescEn = "Classic image writer for USB drives and SD cards. It can also back up an entire USB stick to an image file.",
            DescPt = "Gravador clássico de imagens para USB e cartão SD. Também cria uma imagem de backup do USB inteiro.",
            ReqEs = "Windows 7 o superior y un USB o tarjeta SD.",
            ReqEn = "Windows 7 or later and a USB drive or SD card.",
            ReqPt = "Windows 7 ou superior e um USB ou cartão SD.",
            Url = "https://sourceforge.net/projects/win32diskimager/",
            DownloadUrl = "https://sourceforge.net/projects/win32diskimager/files/latest/download",
            FileName = "win32diskimager-latest.zip", Icon = "rufus"
        },
        new()
        {
            Name = "UNetbootin", Publisher = "UNetbootin", Version = "702",
            Group = "tools", BadgeKey = "Os_Badge_Tool", Size = "≈ 6 MB",
            LicKey = "Os_Lic_Free", HowKey = "Os_How_Tool", Guide = "Etcher",
            DescEs = "Crea USB live de muchas distribuciones directamente desde la app, sin descargar la ISO por tu cuenta.",
            DescEn = "Creates live USBs for many distributions straight from the app, without downloading the ISO yourself.",
            DescPt = "Cria USBs live de muitas distribuições direto do app, sem baixar a ISO por conta própria.",
            ReqEs = "Windows 7 o superior y un USB de 4 GB o más.",
            ReqEn = "Windows 7 or later and a 4 GB or larger USB drive.",
            ReqPt = "Windows 7 ou superior e um USB de 4 GB ou mais.",
            Url = "https://unetbootin.github.io/",
            DownloadUrl = "https://github.com/unetbootin/unetbootin/releases/download/702/unetbootin-windows-702.exe",
            FileName = "unetbootin-windows-702.exe", Icon = "etcher"
        }
    };

    public static void Show(MainWindow owner)
    {
        try
        {
            Build(owner).ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] No se pudo abrir Descargar SO: " + ex.Message);
        }
    }

    /// <summary>Manuales paso a paso (ES/EN/PT) para las herramientas de USB.</summary>
    private static readonly Dictionary<string, (string[] Es, string[] En, string[] Pt)> Guides = new()
    {
        ["Rufus"] = (
            new[]
            {
                "Conecta un USB de 8 GB o más (se borrará todo su contenido).",
                "Ejecuta rufus-4.16.exe descargado; no necesita instalación.",
                "En «Dispositivo» elige tu USB.",
                "En «Selección de arranque» pulsa SELECCIONAR y elige la ISO que descargaste.",
                "Deja las demás opciones por defecto y pulsa EMPEZAR.",
                "Acepta el aviso de borrado y espera hasta que la barra diga LISTO.",
                "Cierra Rufus, expulsa el USB y arranca el PC desde él con F12 / F11 / Esc (según el fabricante)."
            },
            new[]
            {
                "Plug in an 8 GB or larger USB drive (everything on it will be erased).",
                "Run the downloaded rufus-4.16.exe; no installation needed.",
                "Under 'Device' pick your USB drive.",
                "Under 'Boot selection' click SELECT and choose the ISO you downloaded.",
                "Leave the other options at their defaults and click START.",
                "Accept the erase warning and wait until the bar says READY.",
                "Close Rufus, eject the drive and boot your PC from it with F12 / F11 / Esc (varies by vendor)."
            },
            new[]
            {
                "Conecte um USB de 8 GB ou mais (todo o conteúdo será apagado).",
                "Execute o rufus-4.16.exe baixado; não precisa de instalação.",
                "Em «Dispositivo» escolha o seu USB.",
                "Em «Seleção de boot» clique em SELECIONAR e escolha a ISO baixada.",
                "Deixe as demais opções no padrão e clique em INICIAR.",
                "Aceite o aviso de exclusão e espere a barra indicar PRONTO.",
                "Feche o Rufus, ejete o USB e inicie o PC por ele com F12 / F11 / Esc (varia por fabricante)."
            }),
        ["Ventoy"] = (
            new[]
            {
                "Conecta el USB (se borrará todo su contenido).",
                "Descomprime ventoy-1.1.18-windows.zip y ejecuta Ventoy2Disk.exe.",
                "En «Dispositivo» elige tu USB y pulsa INSTALAR.",
                "Confirma los avisos: el USB se formatea y queda con 2 particiones.",
                "Abre el USB en el Explorador y copia ahí tus ISOs (Windows, Ubuntu, etc.).",
                "Puedes guardar varias ISOs en el mismo USB y elegir cuál arrancar cada vez.",
                "Arranca el PC desde el USB (F12 / F11 / Esc): aparece el menú de Ventoy con tus ISOs.",
                "Para actualizar Ventoy después usa el botón ACTUALIZAR; no borra las ISOs guardadas."
            },
            new[]
            {
                "Plug in the USB drive (everything on it will be erased).",
                "Extract ventoy-1.1.18-windows.zip and run Ventoy2Disk.exe.",
                "Under 'Device' pick your USB drive and click INSTALL.",
                "Confirm the prompts: the drive is formatted with 2 partitions.",
                "Open the drive in Explorer and copy your ISOs there (Windows, Ubuntu, etc.).",
                "You can keep several ISOs on the same drive and pick which one to boot each time.",
                "Boot the PC from the USB (F12 / F11 / Esc): Ventoy's menu shows your ISOs.",
                "To upgrade Ventoy later use the UPGRADE button; it keeps the stored ISOs."
            },
            new[]
            {
                "Conecte o USB (todo o conteúdo será apagado).",
                "Extraia o ventoy-1.1.18-windows.zip e execute o Ventoy2Disk.exe.",
                "Em «Dispositivo» escolha o seu USB e clique em INSTALAR.",
                "Confirme os avisos: o USB é formatado com 2 partições.",
                "Abra o USB no Explorador e copie suas ISOs para lá (Windows, Ubuntu etc.).",
                "Você pode manter várias ISOs no mesmo USB e escolher qual iniciar a cada vez.",
                "Inicie o PC pelo USB (F12 / F11 / Esc): o menu do Ventoy mostra suas ISOs.",
                "Para atualizar o Ventoy depois use o botão ATUALIZAR; ele mantém as ISOs salvas."
            }),
        ["Etcher"] = (
            new[]
            {
                "Conecta el USB o la tarjeta SD (se borrará todo su contenido).",
                "Instala y abre la herramienta (balenaEtcher, Win32 Disk Imager o UNetbootin).",
                "Pulsa «Flash from file» / «…» y elige la ISO que descargaste.",
                "En «Select target» / «Device» elige tu USB.",
                "Pulsa «Flash!» / «Write» y espera hasta el final de la verificación.",
                "Al terminar, expulsa el USB y arranca el PC desde él con F12 / F11 / Esc (según el fabricante)."
            },
            new[]
            {
                "Plug in the USB drive or SD card (everything on it will be erased).",
                "Install and open the tool (balenaEtcher, Win32 Disk Imager or UNetbootin).",
                "Click 'Flash from file' / '…' and pick the ISO you downloaded.",
                "Under 'Select target' / 'Device' choose your USB drive.",
                "Click 'Flash!' / 'Write' and wait until verification completes.",
                "When it finishes, eject the drive and boot your PC from it with F12 / F11 / Esc (varies by vendor)."
            },
            new[]
            {
                "Conecte o USB ou cartão SD (todo o conteúdo será apagado).",
                "Instale e abra a ferramenta (balenaEtcher, Win32 Disk Imager ou UNetbootin).",
                "Clique em «Flash from file» / «…» e escolha a ISO baixada.",
                "Em «Select target» / «Device» escolha o seu USB.",
                "Clique em «Flash!» / «Write» e espere a verificação terminar.",
                "Ao concluir, ejete o USB e inicie o PC por ele com F12 / F11 / Esc (varia por fabricante)."
            })
    };

    internal static Window Build(MainWindow owner)
    {
        var palette = Palettes.Current() ?? throw new InvalidOperationException("Sin paleta activa");

        var values = new Dictionary<string, string>
        {
            ["osTitle"] = Loc.Get("Os_Title"),
            ["osSub"] = Loc.Get("Os_Sub"),
            ["osSelectHint"] = Loc.Get("Os_SelectHint"),
            ["osRequirements"] = Loc.Get("Os_Requirements"),
            ["osSize"] = Loc.Get("Os_Size"),
            ["osLicense"] = Loc.Get("Os_License"),
            ["osHowH"] = Loc.Get("Os_How_H"),
            ["osOpen"] = Loc.Get("Os_Open"),
            ["osCopy"] = Loc.Get("Os_Copy"),
            ["osGuide"] = Loc.Get("Os_GuideBtn"),
            ["osClose"] = Loc.Get("Manual_CloseBtn"),
            ["osDownload"] = Loc.Get("Os_DownloadBtn")
        };

        var window = ViewLoader.Load("OsDownload", values);
        ViewLoader.Prepare(window, palette, "OS", owner);
        try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

        new Controller(window, palette).Wire();
        return window;
    }

    private sealed class Controller
    {
        private readonly Window _window;
        private readonly Dictionary<Entry, Button> _buttons = new();
        private readonly Brush _accent;
        private readonly Brush _main;
        private readonly Brush _muted;
        private readonly Brush _border;
        private readonly Brush _card;
        private readonly Brush _input;
        private Entry? _selected;
        private DispatcherTimer? _copyTimer;
        private DispatcherTimer? _downloadTimer;

        public Controller(Window window, Palette palette)
        {
            _window = window;
            _accent = Palettes.ToBrush(palette["Accent"]) ?? Brushes.DodgerBlue;
            _main = Palettes.ToBrush(palette["MainText"]) ?? Brushes.White;
            _muted = Palettes.ToBrush(palette["MutedText"]) ?? Brushes.Gray;
            _border = Palettes.ToBrush(palette["Border"]) ?? Brushes.DimGray;
            _card = Palettes.ToBrush(palette["CardBg"]) ?? Brushes.Transparent;
            _input = Palettes.ToBrush(palette["InputBg"]) ?? Brushes.Black;
        }

        public void Wire()
        {
            var closeX = ViewLoader.Find<Button>(_window, "btnOsClose");
            if (closeX is not null) closeX.Click += (_, _) => Close();
            var close = ViewLoader.Find<Button>(_window, "btnOsBack");
            if (close is not null) close.Click += (_, _) => Close();

            _window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                        _window.DragMove();
                }
                catch { }
            };

            var open = ViewLoader.Find<Button>(_window, "btnOsOpen");
            if (open is not null) open.Click += (_, _) => OpenCurrent();

            var download = ViewLoader.Find<Button>(_window, "btnOsDownload");
            if (download is not null) download.Click += (_, _) => DownloadCurrent();

            var guide = ViewLoader.Find<Button>(_window, "btnOsGuide");
            if (guide is not null) guide.Click += (_, _) => OpenGuide();

            var copy = ViewLoader.Find<Button>(_window, "btnOsCopy");
            if (copy is not null) copy.Click += (_, _) => CopyCurrent();

            SetText("lblOsDisclaimer", Loc.Get("Os_Disclaimer"));

            BuildList();
            if (Entries.Length > 0) Select(Entries[0]);

            ViewLoader.SubBounds(_window, 1080, 740, 1160, 820);
        }

        private void Close()
        {
            try { _copyTimer?.Stop(); } catch { }
            try { _downloadTimer?.Stop(); } catch { }
            try { _window.Close(); } catch { }
        }

        private void BuildList()
        {
            var stack = ViewLoader.Find<StackPanel>(_window, "stackEntries");
            if (stack is null) return;

            string? group = null;
            foreach (var entry in Entries)
            {
                if (!string.Equals(group, entry.Group, StringComparison.Ordinal))
                {
                    group = entry.Group;
                    stack.Children.Add(GroupHeader(GroupTitle(entry.Group)));
                }

                var button = new Button
                {
                    Style = _window.TryFindResource("OsCardButton") as Style,
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    Tag = entry,
                    ToolTip = Desc(entry)
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var tile = new Border
                {
                    Width = 40, Height = 40, CornerRadius = new CornerRadius(8),
                    Background = _input, BorderBrush = _border, BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = BuildIcon(entry.Icon, 22)
                };
                Grid.SetColumn(tile, 0);
                grid.Children.Add(tile);

                var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(new TextBlock
                {
                    Text = entry.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                    Foreground = _main, TextTrimming = TextTrimming.CharacterEllipsis
                });
                texts.Children.Add(new TextBlock
                {
                    Text = entry.Publisher, FontSize = 10.5, Foreground = _muted,
                    Margin = new Thickness(0, 1, 0, 0)
                });
                Grid.SetColumn(texts, 1);
                grid.Children.Add(texts);

                var badge = new TextBlock
                {
                    Text = Loc.Get(entry.BadgeKey), FontSize = 8.5, FontWeight = FontWeights.Bold,
                    Foreground = _accent, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                Grid.SetColumn(badge, 2);
                grid.Children.Add(badge);

                button.Content = grid;
                button.Click += (_, _) => Select(entry);
                _buttons[entry] = button;
                stack.Children.Add(button);
            }
        }

        private FrameworkElement GroupHeader(string text)
        {
            var grid = new Grid { Margin = new Thickness(6, 10, 6, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new Border
            {
                Width = 3, Height = 11, Background = _accent, CornerRadius = new CornerRadius(2),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0)
            });
            var label = new TextBlock
            {
                Text = text.ToUpperInvariant(), FontSize = 9.5, FontWeight = FontWeights.Bold,
                Foreground = _muted, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);
            return grid;
        }

        private string GroupTitle(string group) => group switch
        {
            "windows" => Loc.Get("Os_Group_Windows"),
            "linux" => Loc.Get("Os_Group_Linux"),
            "community" => Loc.Get("Os_Group_Community"),
            _ => Loc.Get("Os_Group_Tools")
        };

        private static string Desc(Entry entry) => Loc.Language switch
        {
            "EN" => entry.DescEn.Length > 0 ? entry.DescEn : Loc.Get(entry.DescKey),
            "PT" => entry.DescPt.Length > 0 ? entry.DescPt : Loc.Get(entry.DescKey),
            _ => entry.DescEs.Length > 0 ? entry.DescEs : Loc.Get(entry.DescKey)
        };

        private static string Req(Entry entry) => Loc.Language switch
        {
            "EN" => entry.ReqEn.Length > 0 ? entry.ReqEn : Loc.Get(entry.ReqKey),
            "PT" => entry.ReqPt.Length > 0 ? entry.ReqPt : Loc.Get(entry.ReqKey),
            _ => entry.ReqEs.Length > 0 ? entry.ReqEs : Loc.Get(entry.ReqKey)
        };

        private void Select(Entry entry)
        {
            _selected = entry;
            foreach (var (item, button) in _buttons)
            {
                bool active = ReferenceEquals(item, entry);
                button.Background = active ? _card : Brushes.Transparent;
                button.BorderBrush = active ? _accent : Brushes.Transparent;
            }

            var hint = ViewLoader.Find<TextBlock>(_window, "lblOsSelectHint");
            if (hint is not null) hint.Visibility = Visibility.Collapsed;
            var detail = ViewLoader.Find<Border>(_window, "panelOsDetail");
            if (detail is not null) detail.Visibility = Visibility.Visible;

            SetText("lblOsName", entry.Name);
            SetText("lblOsMeta", entry.Publisher + " · " + entry.Version);
            SetText("lblOsBadge", Loc.Get(entry.BadgeKey));
            SetText("lblOsDesc", Desc(entry));
            SetText("lblOsReq", Req(entry));
            SetText("lblOsSize", entry.Size);
            SetText("lblOsLic", Loc.Get(entry.LicKey));
            SetText("lblOsHow", Loc.Get(entry.HowKey));

            var iconHost = ViewLoader.Find<Grid>(_window, "gridOsIcon");
            if (iconHost is not null)
            {
                iconHost.Children.Clear();
                iconHost.Children.Add(BuildIcon(entry.Icon, 38));
            }

            var warn = ViewLoader.Find<Border>(_window, "panelOsWarn");
            if (warn is not null) warn.Visibility = entry.Warn ? Visibility.Visible : Visibility.Collapsed;
            SetText("lblOsWarn", Loc.Get("Os_WarnCommunity"));

            var download = ViewLoader.Find<Button>(_window, "btnOsDownload");
            if (download is not null)
            {
                download.Visibility = entry.DownloadUrl.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                download.Content = Loc.Get("Os_DownloadBtn");
            }

            var guide = ViewLoader.Find<Button>(_window, "btnOsGuide");
            if (guide is not null)
            {
                guide.Visibility = entry.Guide.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                guide.Content = Loc.Get("Os_GuideBtn");
            }

            var note = ViewLoader.Find<TextBlock>(_window, "lblOsDlNote");
            if (note is not null) note.Visibility = Visibility.Collapsed;

            var copy = ViewLoader.Find<Button>(_window, "btnOsCopy");
            if (copy is not null && _copyTimer is null) copy.Content = Loc.Get("Os_Copy");
        }

        private void OpenGuide()
        {
            if (_selected is null || _selected.Guide.Length == 0) return;
            if (!Guides.TryGetValue(_selected.Guide, out var guide)) return;
            try
            {
                var palette = Palettes.Current() ?? throw new InvalidOperationException("Sin paleta activa");
                string[] steps = Loc.Language switch { "EN" => guide.En, "PT" => guide.Pt, _ => guide.Es };
                string tool = _selected.Name;

                var window = new Window
                {
                    Title = "OmegaSolver · " + tool,
                    Width = 560, Height = 640, MinWidth = 480, MinHeight = 420,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.CanResize,
                    Background = Palettes.ToBrush(palette["WindowBg"]) ?? Brushes.Black,
                    ShowInTaskbar = false
                };
                ViewLoader.Prepare(window, palette, "OS", _window);
                try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

                window.MouseLeftButtonDown += (_, e) =>
                {
                    try
                    {
                        if (e.OriginalSource is Button) return;
                        if (e.ButtonState == MouseButtonState.Pressed) window.DragMove();
                    }
                    catch { }
                };

                var closeBtn = new Button
                {
                    Content = "✕",
                    Width = 34, Height = 30, FontSize = 13,
                    Background = _input, Foreground = _main,
                    BorderBrush = _border, BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top
                };
                closeBtn.Click += (_, _) => { try { window.Close(); } catch { } };

                var stack = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                stack.Children.Add(new TextBlock
                {
                    Text = Loc.Get("Os_GuideBtn") + " — " + tool,
                    FontSize = 17, FontWeight = FontWeights.Bold, Foreground = _main,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 44, 4)
                });
                stack.Children.Add(new TextBlock
                {
                    Text = Loc.Get("Os_WarnUsb"),
                    FontSize = 11, Foreground = _accent,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 44, 12)
                });

                for (int i = 0; i < steps.Length; i++)
                {
                    var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.Children.Add(new Border
                    {
                        Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
                        Background = _accent, Margin = new Thickness(0, 0, 12, 0),
                        VerticalAlignment = VerticalAlignment.Top,
                        Child = new TextBlock
                        {
                            Text = (i + 1).ToString(), FontSize = 12, FontWeight = FontWeights.Bold,
                            Foreground = Brushes.White,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    });
                    Grid.SetColumn(((Border)row.Children[0]), 0);
                    var text = new TextBlock
                    {
                        Text = steps[i], FontSize = 12.5, Foreground = _main,
                        TextWrapping = TextWrapping.Wrap, LineHeight = 19,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(text, 1);
                    row.Children.Add(text);
                    stack.Children.Add(row);
                }

                var root = new Border
                {
                    Background = Palettes.ToBrush(palette["CardBg"]) ?? Brushes.Transparent,
                    BorderBrush = _border, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10), Padding = new Thickness(24),
                    Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack }
                };
                window.Content = root;
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                Log.Write("[WARN] No se pudo abrir la guía: " + ex.Message);
            }
        }

        private void DownloadCurrent()
        {
            if (_selected is null || _selected.DownloadUrl.Length == 0) return;

            var entry = _selected;
            DownloadCenter.EnqueueFile(
                entry.Name + " · " + entry.Version,
                entry.Publisher,
                entry.DownloadUrl,
                entry.FileName);
            Log.Write($"[os] Descarga encolada: {entry.FileName} ({entry.DownloadUrl})");

            var note = ViewLoader.Find<TextBlock>(_window, "lblOsDlNote");
            if (note is not null)
            {
                note.Text = Loc.Get("Os_DlQueued");
                note.ToolTip = DownloadCenter.Folder;
                note.Visibility = Visibility.Visible;
            }

            var button = ViewLoader.Find<Button>(_window, "btnOsDownload");
            if (button is null) return;
            button.Content = Loc.Get("Os_DlQueuedBtn");
            button.IsEnabled = false;

            _downloadTimer?.Stop();
            _downloadTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _downloadTimer.Tick += (_, _) =>
            {
                try
                {
                    _downloadTimer?.Stop();
                    button.Content = Loc.Get("Os_DownloadBtn");
                    button.IsEnabled = true;
                }
                catch { }
            };
            _downloadTimer.Start();
        }

        private void OpenCurrent()
        {
            if (_selected is null) return;
            try
            {
                Process.Start(new ProcessStartInfo(_selected.Url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Write("[WARN] No se pudo abrir el enlace de descarga: " + ex.Message);
            }
        }

        private void CopyCurrent()
        {
            if (_selected is null) return;
            var copy = ViewLoader.Find<Button>(_window, "btnOsCopy");
            try { Clipboard.SetText(_selected.DownloadUrl.Length > 0 ? _selected.DownloadUrl : _selected.Url); }
            catch (Exception ex)
            {
                Log.Write("[WARN] No se pudo copiar el enlace: " + ex.Message);
                return;
            }
            if (copy is null) return;
            copy.Content = Loc.Get("Os_Copied");
            _copyTimer?.Stop();
            _copyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            _copyTimer.Tick += (_, _) =>
            {
                try
                {
                    _copyTimer?.Stop();
                    copy.Content = Loc.Get("Os_Copy");
                }
                catch { }
            };
            _copyTimer.Start();
        }

        private void SetText(string name, string text)
        {
            if (ViewLoader.Find<TextBlock>(_window, name) is TextBlock block) block.Text = text;
        }

        private FrameworkElement BuildIcon(string kind, double size)
        {
            switch (kind)
            {
                case "windows":
                {
                    var grid = new Grid { Width = size, Height = size };
                    for (int i = 0; i < 4; i++)
                    {
                        var cell = new Border
                        {
                            Width = size * 0.42, Height = size * 0.42,
                            Background = _accent, CornerRadius = new CornerRadius(1.5),
                            HorizontalAlignment = i % 2 == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                            VerticalAlignment = i < 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                            Opacity = 0.95
                        };
                        grid.Children.Add(cell);
                    }
                    return grid;
                }
                case "arch":
                case "manjaro":
                case "endeavour":
                {
                    var path = new Path
                    {
                        Data = Geometry.Parse("M12 3 L21 20 H16.5 L12 11.5 L7.5 20 H3 Z"),
                        Stroke = _accent, StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                        Width = size, Height = size, Stretch = Stretch.Uniform
                    };
                    return path;
                }
                case "kali":
                {
                    var grid = new Grid { Width = size, Height = size };
                    grid.Children.Add(new Ellipse
                    {
                        Width = size, Height = size, Stroke = _accent, StrokeThickness = 1.6
                    });
                    grid.Children.Add(new Ellipse
                    {
                        Width = size * 0.42, Height = size * 0.42,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(size * 0.08, 0, 0, 0),
                        Stroke = _accent, StrokeThickness = 1.6
                    });
                    grid.Children.Add(new Border
                    {
                        Width = size * 0.46, Height = 1.6, Background = _accent,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, size * 0.06, 0)
                    });
                    return grid;
                }
                case "ubuntu":
                case "debian":
                case "mint":
                case "pop":
                case "fedora":
                case "zorin":
                case "suse":
                case "mx":
                case "etcher":
                    return Disc(size, 0.30);
                case "ventoy":
                {
                    var path = new Path
                    {
                        Data = Geometry.Parse("M12 4 L20 8 L12 12 L4 8 Z M4 12 L12 16 L20 12 M4 16 L12 20 L20 16"),
                        Stroke = _accent, StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                        Width = size, Height = size, Stretch = Stretch.Uniform
                    };
                    return path;
                }
                case "rufus":
                {
                    var path = new Path
                    {
                        Data = Geometry.Parse("M9 3 H15 V8 H9 Z M11 8 V14 M13 8 V14 M7 14 H17 V21 H7 Z"),
                        Stroke = _accent, StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                        Width = size, Height = size, Stretch = Stretch.Uniform
                    };
                    return path;
                }
                default:
                {
                    var grid = new Grid { Width = size, Height = size };
                    grid.Children.Add(new Border
                    {
                        Width = size * 0.86, Height = size * 0.86, CornerRadius = new CornerRadius(size * 0.2),
                        BorderBrush = _accent, BorderThickness = new Thickness(1.6)
                    });
                    grid.Children.Add(new Path
                    {
                        Data = Geometry.Parse("M13 2 L6 13 H11 L9 22 L18 10 H12 Z"),
                        Fill = _accent, Width = size * 0.5, Height = size * 0.5,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    return grid;
                }
            }
        }

        private FrameworkElement Disc(double size, double innerRatio)
        {
            var grid = new Grid { Width = size, Height = size };
            grid.Children.Add(new Ellipse
            {
                Width = size, Height = size, Stroke = _accent, StrokeThickness = 1.6
            });
            grid.Children.Add(new Ellipse
            {
                Width = size * innerRatio, Height = size * innerRatio, Fill = _accent
            });
            for (int i = 0; i < 3; i++)
            {
                double angle = i * Math.PI * 2 / 3 - Math.PI / 2;
                double radius = size * 0.31;
                grid.Children.Add(new Ellipse
                {
                    Width = size * 0.13, Height = size * 0.13, Fill = _accent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(Math.Cos(angle) * radius, Math.Sin(angle) * radius, 0, 0)
                });
            }
            return grid;
        }
    }
}
