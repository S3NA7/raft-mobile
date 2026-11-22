# desempenho.ps1 — lê o medidor de desempenho do APK de teste (logcat do celular) e resume a sessão.
#
# Como usar (na pasta C:\RAFT-MOBILE, com o jogo de teste aberto no celular):
#   powershell -ExecutionPolicy Bypass -File ferramentas\desempenho.ps1               lê o que já está no log do celular
#   powershell -ExecutionPolicy Bypass -File ferramentas\desempenho.ps1 -Minutos 20   limpa o log, grava 20 min e resume
#   powershell -ExecutionPolicy Bypass -File ferramentas\desempenho.ps1 -Arquivo x.log   resume um log salvo antes
#
# Compara com o teste de aceite do plano (seção 3): média de 60 fps (aceitável a partir de 55),
# nunca abaixo de 45 e nenhuma travada maior que 100 ms. Os logs ficam em Builds\desempenho\.
# Código de saída: 0 = meta ou aceitável · 1 = abaixo do aceitável · 3 = sem dados/problema · 4 = falta algo no celular.

param(
    [int]$Minutos = 0,
    [string]$Serial,
    [string]$Arquivo
)

. (Join-Path $PSScriptRoot '_comum.ps1')

# Lê as linhas "[Desempenho] t=..." e devolve uma lista de medições (uma a cada 10 s).
function ConvertFrom-LinhasDesempenho([string[]]$linhas) {
    $sessoes = New-Object System.Collections.Generic.List[object]
    $atual = $null
    $ultimoT = -1.0
    foreach ($linha in $linhas) {
        $pos = $linha.IndexOf('[Desempenho] ')
        if ($pos -lt 0) { continue }
        $resto = $linha.Substring($pos + 13)
        $valores = @{}
        foreach ($m in [regex]::Matches($resto, '(\w+)=(\S+)')) { $valores[$m.Groups[1].Value] = $m.Groups[2].Value }

        # "inicio" = o jogo acabou de abrir: começa uma sessão nova com os dados do aparelho.
        if ($resto.StartsWith('inicio')) {
            $atual = [pscustomobject]@{ Info = $valores; Medicoes = New-Object System.Collections.Generic.List[object] }
            $sessoes.Add($atual)
            $ultimoT = -1.0
            continue
        }
        if (-not $valores.ContainsKey('t') -or -not $valores.ContainsKey('fps_med')) { continue } # ex.: "pausa"

        $t = Get-Numero $valores 't'
        # Sem sessão ainda, ou o tempo voltou para trás (o jogo foi reaberto e a linha de início se perdeu).
        if ($null -eq $atual -or $t -lt $ultimoT) {
            $atual = [pscustomobject]@{ Info = @{}; Medicoes = New-Object System.Collections.Generic.List[object] }
            $sessoes.Add($atual)
        }
        $ultimoT = $t
        $atual.Medicoes.Add($valores)
    }
    return $sessoes.ToArray()
}

function Get-Numero($valores, [string]$chave) {
    if (-not $valores.ContainsKey($chave)) { return [double]::NaN }
    return [double]::Parse($valores[$chave], [Globalization.CultureInfo]::InvariantCulture)
}

try {
    Write-Titulo 'Desempenho no celular'
    $pasta = Join-Path $Raiz 'Builds\desempenho'
    New-Item -ItemType Directory -Force $pasta | Out-Null
    $data = Get-Date -Format 'yyyyMMdd-HHmmss'

    if ($Arquivo) {
        if (-not (Test-Path $Arquivo)) { Write-Host "Não achei o arquivo: $Arquivo" -ForegroundColor Red; exit 3 }
        $logSessao = (Resolve-Path $Arquivo).Path
        $linhas = Read-LinhasLog $logSessao
    } else {
        $celular = Select-Celular $Serial
        if (-not $celular) { exit 4 }
        $logSessao = Join-Path $pasta "sessao-$data.log"

        if ($Minutos -gt 0) {
            $limpou = Invoke-Adb @('-s', $celular, 'logcat', '-c')
            if ($limpou.Codigo -ne 0) { throw "Não consegui limpar o log do celular: $($limpou.Texto)" }
            Write-Host "Gravando $Minutos minuto(s). Jogue normalmente no celular e não desconecte o cabo."
            $gravador = Start-Process -FilePath $AdbExe -ArgumentList @('-s', $celular, 'logcat', '-v', 'time', '-s', 'Unity:I') `
                -RedirectStandardOutput $logSessao -PassThru -WindowStyle Hidden
            try {
                for ($minuto = 1; $minuto -le $Minutos; $minuto++) {
                    Start-Sleep -Seconds 60
                    if ($gravador.HasExited) { throw 'A gravação parou sozinha (o cabo foi desconectado?).' }
                    $quantas = 0
                    try { $quantas = @(Read-LinhasLog $logSessao | Where-Object { $_.Contains('[Desempenho] t=') }).Count } catch {}
                    Write-Host "  $minuto de $Minutos min · $quantas medições"
                }
            } finally {
                if (-not $gravador.HasExited) { Stop-Process -Id $gravador.Id -Force }
            }
        } else {
            $r = Invoke-Adb @('-s', $celular, 'logcat', '-d', '-v', 'time', '-s', 'Unity:I') -SegundosLimite 120
            if ($r.Codigo -ne 0) { throw "Não consegui ler o log do celular: $($r.Texto)" }
            [IO.File]::WriteAllText($logSessao, $r.Texto, (New-Object Text.UTF8Encoding $false))
        }
        $linhas = Read-LinhasLog $logSessao
    }

    $sessoes = @(ConvertFrom-LinhasDesempenho $linhas)
    if ($sessoes.Count -eq 0) {
        Write-Host 'Nenhuma medição encontrada.' -ForegroundColor Yellow
        Write-Host '  O medidor só existe no APK de teste (gerar-apk.ps1) e escreve a cada 10 s com o jogo aberto.'
        Write-Host "  Log lido: $logSessao" -ForegroundColor DarkGray
        exit 3
    }
    # Sempre a última sessão: se o jogo acabou de ser reaberto, ela ainda pode estar vazia.
    $sessao = $sessoes[-1]
    if ($sessao.Medicoes.Count -eq 0) {
        Write-Host 'O jogo foi reaberto e ainda não há medições desta vez. Espere uns 10 s e rode de novo.' -ForegroundColor Yellow
        exit 3
    }
    $m = $sessao.Medicoes
    if ($sessoes.Count -gt 1) { Write-Host "O log tem $($sessoes.Count) sessões (o jogo foi reaberto); resumindo a última." -ForegroundColor DarkGray }

    # Planilha (CSV) com uma linha por medição de 10 s.
    $csv = Join-Path $pasta "sessao-$data.csv"
    $m | ForEach-Object { [pscustomobject]$_ } | Export-Csv -Path $csv -NoTypeInformation -Encoding UTF8

    # fps médio = total de quadros / total de segundos medidos (janelas têm durações um pouco diferentes).
    $comPeso = @($m | Where-Object { $_.ContainsKey('quadros') -and $_.ContainsKey('seg') })
    if ($comPeso.Count -eq $m.Count) {
        $somaQuadros = ($m | ForEach-Object { Get-Numero $_ 'quadros' } | Measure-Object -Sum).Sum
        $somaSegundos = ($m | ForEach-Object { Get-Numero $_ 'seg' } | Measure-Object -Sum).Sum
        $fpsMedio = if ($somaSegundos -gt 0) { $somaQuadros / $somaSegundos } else { 0 }
    } else {
        # Log de um APK antigo, sem quadros/seg: média simples.
        $somaSegundos = $m.Count * 10
        $fpsMedio = ($m | ForEach-Object { Get-Numero $_ 'fps_med' } | Measure-Object -Average).Average
    }
    $piorSegundo = ($m | ForEach-Object { Get-Numero $_ 'fps_min' } | Measure-Object -Minimum).Minimum
    $piorQuadro = ($m | ForEach-Object { Get-Numero $_ 'ms_pior' } | Measure-Object -Maximum).Maximum
    $travadas = ($m | ForEach-Object { Get-Numero $_ 'travadas' } | Measure-Object -Sum).Sum
    $memoria = ($m | ForEach-Object { Get-Numero $_ 'mem_mb' } | Measure-Object -Maximum).Maximum
    $termicos = @($m | ForEach-Object { Get-Numero $_ 'termico' } | Where-Object { $_ -ge 0 })
    $bateria = @($m | ForEach-Object { Get-Numero $_ 'bateria_c' } | Where-Object { $_ -ge 0 })
    $duracao = $somaSegundos # só o tempo realmente medido (lacunas no log não contam)
    $alvo = [int](Get-Numero $m[-1] 'alvo_fps')
    if ($alvo -le 0) { $alvo = 60 }

    Write-Titulo 'Resumo da sessão'
    if ($sessao.Info.ContainsKey('aparelho')) { Write-Host "Aparelho: $($sessao.Info['aparelho'])" }
    Write-Host ("Duração medida: {0:0.0} min ({1} medições de 10 s)" -f ($duracao / 60), $m.Count)
    Write-Host ("fps médio: {0:0.0}" -f $fpsMedio)
    Write-Host ("Pior segundo: {0:0.0} fps" -f $piorSegundo)
    Write-Host ("Pior quadro: {0:0} ms · travadas acima de 100 ms: {1}" -f $piorQuadro, $travadas)
    Write-Host ("Memória do Unity: até {0:0} MB" -f $memoria)
    # Média ponderada pelos quadros de cada medição (as janelas de 10 s têm quadros diferentes).
    function Get-MediaPonderada([string]$chave, [switch]$SoPositivos) {
        $linhas = @($m | Where-Object { $_.ContainsKey($chave) -and $_.ContainsKey('quadros') -and (-not $SoPositivos -or (Get-Numero $_ $chave) -ge 0) })
        if ($linhas.Count -eq 0) { return $null }
        $peso = ($linhas | ForEach-Object { Get-Numero $_ 'quadros' } | Measure-Object -Sum).Sum
        if ($peso -le 0) { return $null }
        return (($linhas | ForEach-Object { (Get-Numero $_ $chave) * (Get-Numero $_ 'quadros') } | Measure-Object -Sum).Sum / $peso)
    }
    $cpu = Get-MediaPonderada 'cpu_ms' -SoPositivos
    $gpu = Get-MediaPonderada 'gpu_ms' -SoPositivos
    if ($null -ne $cpu -and $null -ne $gpu -and ($cpu -gt 0 -or $gpu -gt 0)) { Write-Host ("CPU: {0:0.0} ms · GPU: {1:0.0} ms por quadro (média)" -f $cpu, $gpu) }
    # O "1% pior" é calculado em cada janela de 10 s (o celular não manda cada quadro): mostra a média
    # das janelas e a pior janela, para uma travada concentrada não sumir na média.
    $pior1 = Get-MediaPonderada 'ms_1pct' -SoPositivos
    if ($null -ne $pior1 -and $pior1 -gt 0) {
        $pior1Max = ($m | Where-Object { $_.ContainsKey('ms_1pct') } | ForEach-Object { Get-Numero $_ 'ms_1pct' } | Measure-Object -Maximum).Maximum
        Write-Host ("1% pior (por janela de 10 s): {0:0.0} ms em média (≈ {1:0} fps) · pior janela {2:0.0} ms (≈ {3:0} fps)" -f $pior1, (1000 / $pior1), $pior1Max, (1000 / [Math]::Max($pior1Max, 0.001)))
    }
    $desenhos = Get-MediaPonderada 'desenhos' -SoPositivos
    if ($null -ne $desenhos) {
        $desenhosMax = ($m | Where-Object { $_.ContainsKey('desenhos_max') } | ForEach-Object { Get-Numero $_ 'desenhos_max' } | Measure-Object -Maximum).Maximum
        $triMil = Get-MediaPonderada 'tri_mil' -SoPositivos
        Write-Host ("Desenho por quadro: {0:0} chamadas (pico {1:0}) · {2:0} lotes · {3:0} SetPass · {4:0} mil triângulos" -f $desenhos, $desenhosMax, (Get-MediaPonderada 'lotes' -SoPositivos), (Get-MediaPonderada 'setpass' -SoPositivos), $triMil)
    } elseif (@($m | Where-Object { $_.ContainsKey('desenhos') }).Count -gt 0) {
        Write-Host 'Desenho por quadro: o Unity não informou neste APK (use gerar-apk.ps1 -Desenvolvimento).' -ForegroundColor DarkGray
    }
    if ($termicos.Count -gt 0) {
        $maxTermico = [int]($termicos | Measure-Object -Maximum).Maximum
        Write-Host "Aquecimento máximo: $maxTermico (0 normal, 1 leve, 2 moderado, 3 forte, 4 crítico)"
    } else { Write-Host 'Aquecimento: o aparelho não informou' -ForegroundColor DarkGray }
    if ($bateria.Count -gt 0) { Write-Host ("Bateria: {0:0.0} °C no começo, {1:0.0} °C no fim" -f $bateria[0], $bateria[-1]) }

    # Critérios do plano, proporcionais ao limite de fps do jogo (meta de 60 na C0-05).
    $meta = $alvo
    $aceitavel = $alvo * 55 / 60
    $minimo = $alvo * 45 / 60
    if ($alvo -ne 60) {
        Write-Host ''
        Write-Host "Atenção: o jogo está limitado a $alvo fps. O teste de aceite de 60 fps só vale depois da C0-05; comparando com $alvo." -ForegroundColor Yellow
    }

    $problemas = New-Object System.Collections.Generic.List[string]
    if ($fpsMedio -lt $aceitavel) { $problemas.Add(("fps médio {0:0.0} abaixo de {1:0}" -f $fpsMedio, $aceitavel)) }
    if ($piorSegundo -lt $minimo) { $problemas.Add(("pior segundo {0:0.0} fps abaixo de {1:0}" -f $piorSegundo, $minimo)) }
    if ($travadas -gt 0) { $problemas.Add("$travadas travada(s) acima de 100 ms") }

    Write-Host "Log: $logSessao" -ForegroundColor DarkGray
    Write-Host "Planilha: $csv" -ForegroundColor DarkGray
    Write-Host ''
    if ($problemas.Count -gt 0) {
        Write-Host 'ABAIXO DO ACEITÁVEL:' -ForegroundColor Red
        $problemas | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
        exit 1
    }
    if ($fpsMedio -ge $meta - 1) { Write-Host 'DENTRO DA META.' -ForegroundColor Green }
    else { Write-Host 'ACEITÁVEL (abaixo da meta, mas dentro do limite).' -ForegroundColor Yellow }
    exit 0
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
