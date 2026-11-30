# testar.ps1 — roda os testes automáticos (Unity Test Framework) e mostra o resultado em português.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\testar.ps1
#   ... -Filtro Inventario      só os testes cujo nome contém "Inventario"
#   ... -ComGraficos            liga a placa de vídeo (testes que rodam shader, ex.: -Filtro AguaSubmersa)
#
# Os testes ficam em Jogo\Assets\_Projeto\Testes\EditMode (assembly Jogo.Testes).
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = todos passaram · 1 = algum falhou (ou não compilou) · 3 = não deu para saber.

param([string]$Filtro, [switch]$ComGraficos)

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Testes automáticos'
    $resultado = Join-Path $PastaLogs 'testes-resultado.xml'
    if (Test-Path $resultado) { Remove-Item $resultado -Force }

    # -runTests já fecha o Unity sozinho no fim (não usar -quit).
    $argumentos = @('-buildTarget', 'Android', '-runTests', '-testPlatform', 'EditMode', '-testResults', "`"$resultado`"")
    if ($Filtro) { $argumentos += @('-testFilter', $Filtro) }
    Write-Host 'Abrindo o Unity 6.3 sem janela para rodar os testes...'
    $r = Invoke-UnityBatch -NomeLog 'testar.log' -Argumentos $argumentos -ComGraficos:$ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($dica -and -not (Test-Path $resultado)) { Write-Host "Não deu para saber: $dica" -ForegroundColor Red; exit 3 }
    if ($msgs.Erros.Count -gt 0) {
        Write-Mensagens $msgs.Erros 'ERRO' Red
        Write-Host 'O código não compilou, então os testes não rodaram.' -ForegroundColor Red
        exit 1
    }
    if (-not (Test-Path $resultado)) {
        Write-Host 'Não deu para saber: o Unity não gerou o arquivo de resultado dos testes.' -ForegroundColor Red
        Write-FimDoLog $msgs.Linhas 25
        exit 3
    }

    [xml]$xml = Get-Content $resultado -Encoding UTF8
    $execucao = $xml.'test-run'
    $total = [int]$execucao.total
    $passaram = [int]$execucao.passed
    $falharam = [int]$execucao.failed
    $ignorados = [int]$execucao.skipped

    # Lista cada teste: nome da classe e do teste, com a mensagem de quem falhou.
    foreach ($caso in $xml.SelectNodes('//test-case')) {
        $nome = "$($caso.classname.Split('.')[-1]).$($caso.name)"
        if ($caso.result -eq 'Passed') {
            Write-Host "  [OK]    $nome" -ForegroundColor Green
        } elseif ($caso.result -eq 'Failed') {
            Write-Host "  [FALHOU] $nome" -ForegroundColor Red
            $mensagem = $caso.failure.message.InnerText
            if ($mensagem) { Write-Host "      $($mensagem.Trim())" }
        } else {
            Write-Host "  [PULADO] $nome" -ForegroundColor DarkGray
        }
    }

    Write-Titulo 'Resultado'
    Write-Host "Testes: $total · passaram: $passaram · falharam: $falharam · pulados: $ignorados"
    Write-Host "Detalhes: $resultado" -ForegroundColor DarkGray
    if ($total -eq 0) { Write-Host 'Nenhum teste encontrado.' -ForegroundColor Yellow; exit 3 }
    if ($falharam -gt 0) { Write-Host 'Algum teste FALHOU.' -ForegroundColor Red; exit 1 }
    Write-Host 'Todos os testes passaram.' -ForegroundColor Green
    exit 0
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
