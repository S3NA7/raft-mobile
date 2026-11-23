# provar-combate.ps1 — prova da E6 no jogo: cada arma mata o tubarão e o canhão acerta o alvo a 40 m.
#
# Como usar (na pasta C:\RAFT-MOBILE, Unity Hub aberto e o editor fechado):
#   powershell -ExecutionPolicy Bypass -File ferramentas\provar-combate.ps1
#
# Abre a cena de estresse no Play, simula os toques e mira a cabeça no alvo (Qualidade/ProvaCombate.cs).
# Relatório: Jogo\Logs\prova-combate.txt. Código de saída: 0 = tudo provado · 1 = alguma arma falhou · 3 = problema no script.

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Prova de combate (E6)'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.ProvarCombate')
    $r = Invoke-UnityBatch -NomeLog 'provar-combate.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[ProvaCombate]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    $relatorio = Join-Path $Raiz 'Jogo\Logs\prova-combate.txt'
    if (Test-Path $relatorio) { Get-Content $relatorio -Encoding UTF8 | ForEach-Object { Write-Host "  $_" } }
    if ($r.Codigo -ne 0) { Write-Host 'A prova não passou.' -ForegroundColor Red; Write-FimDoLog $msgs.Linhas 25; exit 1 }
    Write-Host 'Prova de combate: tudo certo.' -ForegroundColor Green
    exit 0
} catch {
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
