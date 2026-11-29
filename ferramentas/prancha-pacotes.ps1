# prancha-pacotes.ps1 — pranchas dos pacotes KayKit, 1920×1080, com páginas automáticas.
# Requer Unity Hub aberto e editor fechado. Não executar durante medições no celular.
# Saída: Capturas/pranchas/<Pacote>.png, páginas _02... e indice.txt.
# Códigos de saída: os mesmos de rodar-no-unity.ps1 (0, 1 ou 3).

$ErrorActionPreference = 'Stop'
try {
    & (Join-Path $PSScriptRoot 'rodar-no-unity.ps1') `
        -Metodo 'Jogo.Ferramentas.PranchaPacotes.Fotografar' -ComGraficos
    exit $LASTEXITCODE
} catch {
    Write-Host "Falha ao gerar as pranchas: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
