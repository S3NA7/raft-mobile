# rodar-no-play.ps1 — roda pelo terminal uma tarefa que precisa do jogo no Play (TarefaDePlay).
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\rodar-no-play.ps1 -Metodo Jogo.Ferramentas.Classe.MetodoPeloTerminal
#
# O método de editor chama o ExecutorNoPlay (entra no Play, roda a tarefa e fecha o Unity sozinho).
# Usa placa de vídeo e NÃO usa -quit. Mostra as linhas "[ExecutorNoPlay]" e "[Marca]" da tarefa.
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = a tarefa deu certo · 1 = falhou · 3 = não deu para saber.

param([Parameter(Mandatory)][string]$Metodo)

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo "Rodar no Play: $Metodo"
    $nomeLog = 'play-' + ($Metodo.Split('.')[-2]) + '.log'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', $Metodo)
    $r = Invoke-UnityBatch -NomeLog $nomeLog -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    if (-not $msgs.LogEncontrado) { Write-Host 'Não deu para saber: o Unity não gerou o log.' -ForegroundColor Red; exit 3 }
    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($r.Codigo -ne 0 -and $dica -and $msgs.Erros.Count -eq 0) { Write-Host "Não deu para saber: $dica" -ForegroundColor Red; exit 3 }
    Write-Mensagens $msgs.Erros 'ERRO' Red

    # Linhas das tarefas ("[Marca] texto") e exceções.
    $msgs.Linhas | Where-Object { $_ -match '^\[[A-Za-zÀ-ú]+\] ' -and $_ -notmatch '^\[(Licensing|Physics|Project|Subsystems|MODES|UnityMemory|Package)' } |
        Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    $msgs.Linhas | Where-Object { $_ -match 'Exception:' } | Select-Object -Unique -First 10 | ForEach-Object { Write-Host "  [EXCEÇÃO] $_" -ForegroundColor Red }
    Write-Host "Log completo: $($r.Log)" -ForegroundColor DarkGray

    if ($msgs.Erros.Count -gt 0) { Write-Host 'Não compilou.' -ForegroundColor Red; exit 1 }
    # Código 0 sozinho não basta: a tarefa tem que ter terminado e o passo final não pode ter dado erro.
    $terminou = @($msgs.Linhas | Where-Object { $_.StartsWith('[ExecutorNoPlay] Terminou:') }).Count -gt 0
    $erroExecutor = @($msgs.Linhas | Where-Object { $_.StartsWith('[ExecutorNoPlay] ERRO') }).Count -gt 0
    if ($r.Codigo -eq 0 -and $terminou -and -not $erroExecutor) { Write-Host 'A tarefa deu certo.' -ForegroundColor Green; exit 0 }
    Write-Host 'A tarefa FALHOU (veja acima).' -ForegroundColor Red
    exit 1
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
