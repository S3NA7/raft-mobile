# Ferramentas do terminal — como usar

Todos os comandos são rodados na pasta `C:\RAFT-MOBILE`, no PowerShell.

**Antes de tudo:** deixe o **Unity Hub aberto** (pode minimizar) e o **editor do Unity fechado**.
O Hub deste PC é um app empacotado do Windows e guarda a licença numa pasta só dele: sem o Hub aberto, o Unity do terminal diz que não tem licença.

| O que fazer | Comando |
|---|---|
| Compilar e ver erros/avisos em português | `powershell -ExecutionPolicy Bypass -File ferramentas\compilar.ps1` |
| Gerar o APK de teste (`Builds\jogo-teste.apk`) | `powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1` |
| Instalar no celular e abrir o jogo | `powershell -ExecutionPolicy Bypass -File ferramentas\instalar.ps1` |

Códigos de saída: `0` deu certo · `1` erro · `2` só avisos (compilar) · `3` não deu para saber · `4` falta algo no celular (instalar).

## Preparar o Samsung Galaxy S24 FE (só uma vez)

1. **Modo desenvolvedor:** Configurações > Sobre o telefone > Informações do software > toque **7 vezes** em **Número de compilação** e digite o PIN.
2. **Depuração USB:** Configurações > **Opções do desenvolvedor** (no fim da lista) > ligue **Depuração USB** > OK.
3. **Proteção automática:** Configurações > Segurança e privacidade > **Proteção automática** (Auto Blocker) > **desligada**. Ela bloqueia os comandos pelo cabo. Pode religar depois dos testes.
4. **Conectar:** cabo USB-C **de dados** no PC, tela desbloqueada > em "Permitir depuração USB?" marque **Sempre permitir neste computador** > **Permitir**.

Se o `instalar.ps1` disser "Nenhum celular encontrado", confira o cabo e os passos 2 e 3.
