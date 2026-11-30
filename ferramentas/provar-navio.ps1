# provar-navio.ps1 — prova da E9 no jogo: render, abordar, andar no convés com ondas grandes, saquear, afundar.
#
# Como usar (na pasta C:\RAFT-MOBILE, Unity Hub aberto e o editor fechado):
#   powershell -ExecutionPolicy Bypass -File ferramentas\provar-navio.ps1
#
# Abre a cena de estresse no Play, força o navio e simula o jogador (Qualidade/ProvaNavio.cs).
# Relatório: Jogo\Logs\prova-navio.txt. Código de saída: 0 = tudo provado · 1 = alguma etapa falhou · 3 = problema no script.

#   ... -Ilha comum | vulcao | encostada   FIX-02: ilha no caminho do navio (relatório: Logs\prova-navio-ilha.txt)

param([int]$Tier = 1, [switch]$Fotos,
    [ValidateSet('', 'comum', 'savana', 'caverna', 'pirata', 'vulcao', 'encostada')][string]$Ilha = '') # -Tier 2: navio médio com atiradores (E11) · -Fotos: quadros dos estados em Capturas\navio-T<tier> (M1-02/M2-02)

. (Join-Path $PSScriptRoot '_comum.ps1')
$env:JOGO_TIER_NAVIO = "$Tier"
$env:JOGO_FOTOS_NAVIO = if ($Fotos) { '1' } else { '' }
$env:JOGO_ILHA_NAVIO = $Ilha
$metodo = if ($Ilha) { 'ProvarNavioIlha' } else { 'ProvarNavio' }
$arquivoRelatorio = if ($Ilha) { 'prova-navio-ilha.txt' } else { 'prova-navio.txt' }

try {
    Write-Titulo 'Prova do navio pirata (E9)'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', "Jogo.Ferramentas.FotografoAutomatico.$metodo")
    $r = Invoke-UnityBatch -NomeLog 'provar-navio.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[ProvaNavio]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    $relatorio = Join-Path $Raiz "Jogo\Logs\$arquivoRelatorio"
    if (Test-Path $relatorio) { Get-Content $relatorio -Encoding UTF8 | ForEach-Object { Write-Host "  $_" } }
    if ($r.Codigo -ne 0) { Write-Host 'A prova não passou.' -ForegroundColor Red; Write-FimDoLog $msgs.Linhas 25; exit 1 }
    Write-Host 'Prova do navio: tudo certo.' -ForegroundColor Green
    exit 0
} catch {
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
