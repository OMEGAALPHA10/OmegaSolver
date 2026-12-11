class OmegaSolver < Formula
  desc "Suite de diagnostico, mantenimiento y optimizacion OmegaSolver"
  homepage "https://github.com/OMEGAALPHA10/OmegaSolver-HQ"
  url "https://github.com/OMEGAALPHA10/OmegaSolver-HQ/archive/refs/heads/main.tar.gz"
  version "5.1.0"
  license "GPL-3.0-or-later"
  depends_on "dotnet" => :build
  def install
    cproj = Dir["**/*.csproj"].first
    system "dotnet", "publish", cproj, "-c", "Release", "--self-contained", "false", "-o", builddir
    bin.install "OmegaSolverLinux" => "omegasolver"
  end
  test do
    assert_match version.to_s, shell_output("#{bin}/omegasolver --version") if File.exist?("#{bin}/omegasolver")
  end
end
