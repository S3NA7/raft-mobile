# provar-final.ps1 — prova do final (E12): farol, passagem especial, 3 sinais, resgate, modo livre.
#
# Como usar (na pasta C:\RAFT-MOBILE, Unity Hub aberto e o editor fechado):
#   powershell -ExecutionPolicy Bypass -File ferramentas\provar-final.ps1
#
# Abre a cena de estresse no Play, liga o farol e dispara os sinalizadores (Qualidade/ProvaFinal.cs).
# Relatório: Jogo\Logs\prova-final.txt. Código de saída: 0 = tudo provado · 1 = alguma etapa falhou · 3 = problema no script.

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Prova do final (E12)'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.ProvarFinal')
    $r = Invoke-UnityBatch -NomeLog 'provar-final.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[ProvaFinal]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    $relatorio = Join-Path $Raiz 'Jogo\Logs\prova-final.txt'
    if (Test-Path $relatorio) { Get-Content $relatorio -Encoding UTF8 | ForEach-Object { Write-Host "  $_" } }
    if ($r.Codigo -ne 0) { Write-Host 'A prova não passou.' -ForegroundColor Red; Write-FimDoLog $msgs.Linhas 25; exit 1 }
    Write-Host 'Prova do final: tudo certo.' -ForegroundColor Green
    exit 0
} catch {
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
