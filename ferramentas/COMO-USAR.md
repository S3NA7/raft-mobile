# Ferramentas do terminal — como usar

Todos os comandos são rodados na pasta `C:\RAFT-MOBILE`, no PowerShell.

**Antes de tudo:** deixe o **Unity Hub aberto** (pode minimizar) e o **editor do Unity fechado**.
O Hub deste PC é um app empacotado do Windows e guarda a licença numa pasta só dele: sem o Hub aberto, o Unity do terminal diz que não tem licença.

| O que fazer | Comando |
|---|---|
| Compilar e ver erros/avisos em português | `powershell -ExecutionPolicy Bypass -File ferramentas\compilar.ps1` |
| Gerar o APK de teste (`Builds\jogo-teste.apk`) | `powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1` |
| Instalar no celular e abrir o jogo | `powershell -ExecutionPolicy Bypass -File ferramentas\instalar.ps1` |
| APK só com a cena de estresse (`Builds\jogo-estresse.apk`) | `powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -Estresse` |
| Medir o desempenho no celular (5 minutos) | `powershell -ExecutionPolicy Bypass -File ferramentas\desempenho.ps1 -Minutos 5` |
| Rodar os testes automáticos | `powershell -ExecutionPolicy Bypass -File ferramentas\testar.ps1` |
| Tirar os prints das 9 vistas (`Capturas\ultimas\`) e comparar com o "antes" | `powershell -ExecutionPolicy Bypass -File ferramentas\fotografar.ps1` |
| Rodar uma função de editor | `powershell -ExecutionPolicy Bypass -File ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.Classe.Metodo` |
| Rodar uma tarefa no Play (ex.: viagem de 10 km) | `powershell -ExecutionPolicy Bypass -File ferramentas\rodar-no-play.ps1 -Metodo Jogo.Ferramentas.TesteViagemAutomatico.RodarPeloTerminal` |
| Medir o lixo de memória por quadro (Profiler) | `powershell -ExecutionPolicy Bypass -File ferramentas\medir-lixo.ps1` |
| **Teste completo no celular (um comando, ~13 min)** | `powershell -ExecutionPolicy Bypass -File ferramentas\teste-celular.ps1` |
| Montar as comparações "antes \| depois" (`Capturas\comparar\`) | `powershell -ExecutionPolicy Bypass -File ferramentas\comparar-prints.ps1` |
| Os prints atuais viram o novo "antes" (só depois de o Arthur aprovar) | `powershell -ExecutionPolicy Bypass -File ferramentas\comparar-prints.ps1 -Aprovar` |
| Pedir revisão ao Antigravity | `powershell -ExecutionPolicy Bypass -File ferramentas\revisar-antigravity.ps1 -Arquivo pedido.txt -ComDiff` |

**Enquanto o celular mede, não abra o Unity** (nem pelos scripts): ele reinicia o adb e a medição cai.

Códigos de saída: `0` deu certo · `1` erro · `2` só avisos (compilar) · `3` não deu para saber · `4` falta algo no celular (instalar).

## Preparar o Samsung Galaxy S24 FE (só uma vez)

1. **Modo desenvolvedor:** Configurações > Sobre o telefone > Informações do software > toque **7 vezes** em **Número de compilação** e digite o PIN.
2. **Depuração USB:** Configurações > **Opções do desenvolvedor** (no fim da lista) > ligue **Depuração USB** > OK.
3. **Proteção automática:** Configurações > Segurança e privacidade > **Proteção automática** (Auto Blocker) > **desligada**. Ela bloqueia os comandos pelo cabo. Pode religar depois dos testes.
4. **Conectar:** cabo USB-C **de dados** no PC, tela desbloqueada > em "Permitir depuração USB?" marque **Sempre permitir neste computador** > **Permitir**.

Se o `instalar.ps1` disser "Nenhum celular encontrado", confira o cabo e os passos 2 e 3.

**Sem cabo (depuração por Wi-Fi):** em Opções do desenvolvedor > Depuração por Wi-Fi, use o "Endereço IP e porta" da tela:
`& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" connect 192.168.0.6:46747`
(a porta muda quando a depuração por Wi-Fi é religada; o PC já está pareado como `pc@S3NA7`). Depois disso todos os scripts funcionam igual.
