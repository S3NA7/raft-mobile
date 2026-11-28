using System.Collections;
using System.IO;
using System.Text;
using Jogo.Core;
using Jogo.Eventos;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Prova do final (E12, GDD 14) no Play: farol ligado à noite → avião circulando → 1ª passagem com só 2
    /// sinais (falha e volta) → 2ª passagem com 3 sinais → resgate → modo livre (concluído e encontros
    /// liberados). Roda pelo editor (ferramentas\provar-final.ps1). Relatório em Logs\prova-final.txt.
    /// </summary>
    public class ProvaFinal : TarefaDePlay
    {
        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            var rel = new StringBuilder();
            rel.AppendLine("Prova do final E12 — " + System.DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            Partida partida = Partida.Instancia;
            float espera = 10f;
            while (DiretorFinal.Instancia == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            DiretorFinal diretor = DiretorFinal.Instancia;
            if (partida == null || diretor == null) { Terminar(false, "faltou Partida ou DiretorFinal"); yield break; }
            partida.Invencivel = true;
            partida.Dar(Sinalizador.IdPistola, 1);
            partida.Dar(Sinalizador.IdCartucho, 10);

            // Estação Farol de Resgate DE VERDADE (M0-01): construída numa fundação livre e ligada pelo Usar.
            partida.Estado.final.farolForcado = false;
            var jangada = partida.Jangada;
            bool construiu = false;
            Vector2Int celulaFarol = default;
            foreach (CelulaJangada c in jangada.Dados.celulas)
            {
                var cel = new Vector2Int(c.x, c.z);
                if (!jangada.PodeColocarEstacao(cel)) continue;
                if (jangada.AdicionarEstacao(cel, DiretorFinal.TipoEstacaoFarol)) { construiu = true; celulaFarol = cel; break; }
            }
            DadosEstacao farol = construiu ? jangada.Dados.Estacao(celulaFarol.x, celulaFarol.y) : null;
            yield return null;
            bool ligou = farol != null &&
                Jogo.Construcao.Estacoes.Interagir(jangada, farol, new Jogo.Interacao.ContextoInteracao(partida, null)) == Jogo.Interacao.ResultadoInteracao.Concluida &&
                farol.ativa;
            bool lampada = construiu && GameObject.Find("Estacao " + DiretorFinal.TipoEstacaoFarol) != null;
            rel.AppendLine($"estação farol real: construída {(construiu ? "SIM" : "NÃO")}, modelo na jangada {(lampada ? "SIM" : "NÃO")}, ligada pelo Usar {(ligou ? "SIM" : "NÃO")}");
            bool ok = construiu && ligou && lampada;
            if (!ok) { Directory.CreateDirectory(PastaLogs); File.WriteAllText(Path.Combine(PastaLogs, "prova-final.txt"), rel.ToString(), new UTF8Encoding(false)); Terminar(false, rel.ToString()); yield break; }

            for (int passagem = 1; passagem <= 2; passagem++)
            {
                partida.Estado.horaDoDia = 0.9f;
                diretor.DepuracaoNoite(); // segura a noite e encurta a espera (o farol é o da estação)
                espera = 40f;
                while (diretor.Etapa != EtapaFinal.Passagem && espera > 0f) { espera -= Time.deltaTime; partida.Estado.horaDoDia = 0.9f; yield return null; }
                bool chegou = diretor.Etapa == EtapaFinal.Passagem;
                bool bloqueou = DiretorEncontros.Instancia == null || DiretorEncontros.Instancia.BloqueadoPeloFinal;
                rel.AppendLine($"passagem {passagem}: avião chegou {(chegou ? "SIM" : "NÃO")}; encontros comuns bloqueados {(bloqueou ? "SIM" : "NÃO")}");
                ok &= chegou && bloqueou;
                if (!chegou) break;

                int tiros = passagem == 1 ? 2 : 3; // a 1ª falha de propósito
                Vector3 origem = partida.Jogador.Cabeca.position;
                for (int i = 0; i < tiros; i++)
                {
                    yield return new WaitForSeconds(2.5f);
                    Sinalizador.TentarDisparar(partida, origem, Vector3.up + Vector3.forward * 0.2f);
                }
                rel.AppendLine($"  {tiros} sinais disparados, vistos {diretor.SinaisVistos}");
                if (passagem == 1)
                {
                    // Espera o avião ir embora e o farol continuar ligado.
                    espera = 140f;
                    while (diretor.Etapa == EtapaFinal.Passagem && espera > 0f) { espera -= Time.deltaTime; partida.Estado.horaDoDia = 0.9f; yield return null; }
                    bool voltou = diretor.Etapa == EtapaFinal.FarolLigado;
                    DadosEstacao depois = jangada.Dados.Estacao(celulaFarol.x, celulaFarol.y);
                    rel.AppendLine($"  estação do farol depois da passagem: {(depois == null ? "SUMIU (destruída?)" : depois.tipo + (depois.ativa ? ", ligada" : ", DESLIGADA"))}; fundações {jangada.Dados.celulas.Count}");
                    rel.AppendLine($"  com 2 sinais o avião foi embora e o farol segue ligado: {(voltou ? "SIM" : "NÃO")} ({diretor.Etapa})");
                    ok &= voltou;
                }
            }

            espera = 5f;
            while (diretor.Etapa == EtapaFinal.Passagem && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            bool resgate = diretor.Etapa == EtapaFinal.Resgate || diretor.Etapa == EtapaFinal.Concluido;
            rel.AppendLine($"3 sinais → resgate: {(resgate ? "SIM" : "NÃO")} ({diretor.Etapa})");
            ok &= resgate;

            espera = 75f;
            while (diretor.Etapa != EtapaFinal.Concluido && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.6f);
            bool concluido = diretor.Etapa == EtapaFinal.Concluido && partida.Estado.final.concluido;
            bool liberou = DiretorEncontros.Instancia == null || !DiretorEncontros.Instancia.BloqueadoPeloFinal;
            rel.AppendLine($"resgatado (modo livre): {(concluido ? "SIM" : "NÃO")}; aviões e piratas liberados de novo: {(liberou ? "SIM" : "NÃO")}");
            ok &= concluido && liberou;

            // A tela do resgate abre sozinha uns 4 s depois (e pausa o jogo: espera em tempo real).
            yield return new WaitForSecondsRealtime(5.5f);
            var hud = FindAnyObjectByType<Jogo.UI.HUD>();
            bool tela = hud != null && hud.FinalAberto && PausaJogo.Pausado;
            rel.AppendLine($"tela do resgate abriu e pausou: {(tela ? "SIM" : "NÃO")}");
            ok &= tela;

            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(Path.Combine(PastaLogs, "prova-final.txt"), rel.ToString(), new UTF8Encoding(false));
            Debug.Log("[ProvaFinal] " + rel.ToString().TrimEnd().Replace("\n", " | "));
            Terminar(ok, rel.ToString().TrimEnd().Replace("\n", " | "));
        }
    }
}
