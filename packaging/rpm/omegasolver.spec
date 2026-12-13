Name:           omega-solver
Version:        5.1.0
Release:        1%{?dist}
Summary:        Suite de diagnostico, mantenimiento y optimizacion OmegaSolver
License:        GPL-3.0-or-later
URL:            https://github.com/OMEGAALPHA10/OmegaSolver
Source0:        %{name}-%{version}-linux-x64.tar.gz
BuildArch:      x86_64
Requires:       openssl-libs
%description
Suite modular de diagnostico de hardware, limpieza, tweaks de privacidad
y rendimiento. Version 5.1.0 para Linux.
%prep
%setup -q
%install
mkdir -p %{buildroot}%{_bindir}
mkdir -p %{buildroot}%{_datadir}/applications
install -m 755 OmegaSolverLinux %{buildroot}%{_bindir}/omegasolver
install -m 644 packaging/linux/omega-solver.desktop %{buildroot}%{_datadir}/applications/omega-solver.desktop
%files
%{_bindir}/omegasolver
%{_datadir}/applications/omega-solver.desktop
%changelog
* Sun Dec 13 2026 OMEGA_ALPHA <omegasolver@users.noreply.github.com> - 5.1.0-1
- Lanzamiento estable Linux 5.1.0 (sin BetaGate, multiplataforma)
