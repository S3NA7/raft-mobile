# compilar.ps1 — compila o projeto pelo terminal e mostra erros e avisos em português.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\compilar.ps1
#
# - Com o Unity FECHADO: abre o Unity 6.3 sem janela (batchmode), compila para Android, confere
#   todos os shaders (Editor/VerificarShaders.cs) e fecha. Precisa do Unity Hub aberto (licença).
# - Com o Unity ABERTO: não abre outro; lê a última compilação no log do editor.
#
# Código de saída: 0 = tudo limpo · 1 = erros · 2 = só avisos · 3 = não deu para saber (Unity falhou, log ausente...).

. (Join-Path $PSScriptRoot '_comum.ps1')

function Stop-Inconclusivo([string]$motivo, [string[]]$linhasLog) {
    Write-Host ''
    Write-Host "Não deu para saber se compilou: $motivo" -ForegroundColor Red
    if ($linhasLog) {
        Write-Host 'Últimas linhas do log:' -ForegroundColor DarkGray
        Write-FimDoLog $linhasLog 30
    }
    exit 3
}

try {
    Write-Titulo 'Compilar o projeto'

    $falhaUnity = $false
    if (Test-EditorAberto) {
        $logUsado = Get-LogDoEditorAberto
        Write-Host 'O editor do Unity está aberto com este projeto, então não vou abrir outro.' -ForegroundColor Yellow
        if (-not $logUsado) { Stop-Inconclusivo 'o editor foi aberto mandando o log para a própria tela (-logFile -), sem arquivo para ler.' $null }
        Write-Host "Lendo a última compilação no log do editor: $logUsado"
        $msgs = Read-MensagensCompilacao -CaminhoLog $logUsado -SoUltimaCompilacao
        if (-not $msgs.LogEncontrado) { Stop-Inconclusivo 'o log do editor não existe ou está vazio.' $null }
        if (-not (Test-LogDoProjeto $msgs.Linhas)) {
            Stop-Inconclusivo 'o log do editor não é deste projeto (pode ser de outro Unity aberto).' $null
        }
        if (-not $msgs.CompilacaoTerminou) {
            Stop-Inconclusivo 'o Unity ainda está compilando. Espere terminar e rode de novo.' $null
        }
        $falhaUnity = ($msgs.CompilacaoFalhou -and $msgs.Erros.Count -eq 0)
        if ($msgs.Erros.Count -eq 0 -and $msgs.ShaderAntigos.Count -gt 0) {
            Write-Mensagens $msgs.ShaderAntigos 'ERRO DE SHADER ANTIGO' DarkYellow
            Stop-Inconclusivo 'houve erro de shader antes da última compilação e não dá para saber se ele ainda vale. Feche o Unity e rode de novo (sem o editor aberto, o script confere todos os shaders).' $null
        }
    } else {
        Write-Host 'Abrindo o Unity 6.3 sem janela para compilar (pode levar alguns minutos)...'
        # Depois de compilar, o VerificarShaders confere todos os shaders (o Unity não repete erro de shader já importado).
        $argumentos = @('-quit', '-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.VerificarShaders.Verificar')
        # -ComGraficos: sem placa de vídeo o Unity não compila o código dos shaders e não acharia os erros.
        $r = Invoke-UnityBatch -NomeLog 'compilar.log' -Argumentos $argumentos -ComGraficos
        Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
        $logUsado = $r.Log
        $msgs = Read-MensagensCompilacao -CaminhoLog $logUsado
        if (-not $msgs.LogEncontrado) { Stop-Inconclusivo 'o Unity não gerou o log.' $null }
        $falhaUnity = ($r.Codigo -ne 0 -and $msgs.Erros.Count -eq 0)
        $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
        if ($falhaUnity -and $dica) { Stop-Inconclusivo $dica $null }
        $shadersConferidos = @($msgs.Linhas | Where-Object { $_.Contains('[VerificarShaders] Conferidos:') }).Count -gt 0
        if (-not $falhaUnity -and $msgs.Erros.Count -eq 0 -and -not $shadersConferidos) {
            Stop-Inconclusivo 'a conferência dos shaders (VerificarShaders) não rodou.' $msgs.Linhas
        }
    }

    Write-Mensagens $msgs.Erros 'ERRO' Red
    Write-Mensagens $msgs.Avisos 'AVISO' Yellow
    Write-Mensagens $msgs.AvisosPacotes 'AVISO DE PACOTE' DarkYellow

    Write-Titulo 'Resultado'
    Write-Host "Erros: $($msgs.Erros.Count)"
    Write-Host "Avisos no nosso código: $($msgs.Avisos.Count)"
    Write-Host "Avisos dentro de pacotes da Unity: $($msgs.AvisosPacotes.Count)"
    Write-Host "Log completo: $logUsado" -ForegroundColor DarkGray

    if ($falhaUnity) { Stop-Inconclusivo 'o Unity fechou com falha, mas sem erro de compilação reconhecido.' $msgs.Linhas }
    if ($msgs.Erros.Count -gt 0) {
        Write-Host 'Compilação com ERROS.' -ForegroundColor Red
        exit 1
    }
    if ($msgs.Avisos.Count + $msgs.AvisosPacotes.Count -gt 0) {
        Write-Host 'Compilou, mas com AVISOS (a regra do projeto é zero avisos no Console).' -ForegroundColor Yellow
        exit 2
    }
    Write-Host 'Compilou sem erros nem avisos.' -ForegroundColor Green
    Write-Host 'Conferido: código C# e importação dos shaders. As variações dos shaders para Android só são compiladas ao gerar o APK.' -ForegroundColor DarkGray
    exit 0
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
