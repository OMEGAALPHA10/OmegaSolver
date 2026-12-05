# Cierra OmegaSolver si esta corriendo antes de actualizar/desinstalar
Get-Process -Name 'OmegaSolver' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
