using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Inimigos.Piratas;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// FIX-02: com uma ilha entre o navio e a jangada, o navio contorna, chega ao combate, se rende e encosta sem nenhuma
    /// ponta do casco passar da costa. Mede todo quadro. Cenários (variável JOGO_ILHA_NAVIO):
    /// "comum" e "vulcao" (ilha no meio do caminho) e "encostada" (jangada colada na ilha comum).
    /// Roda por ferramentas\provar-navio.ps1 -Ilha X. Relatório em Logs\prova-navio-ilha.txt.
    /// </summary>
    public class ProvaNavioIlha : TarefaDePlay
    {
        private readonly StringBuilder relatorio = new StringBuilder();
        private Vector3 centroIlha;
        private float raioCosta;
        private bool ilhaTematica;

        // Medidas do quadro a quadro.
        private bool medindo;
        private NavioPirata navio;
        private Jangada jangada;
        private float menorDistancia = float.MaxValue, menorFolga = float.MaxValue, menorJangada = float.MaxValue;
        private int quadros, penetracoes;
        private float maiorSalto;
        private Vector3 posicaoAntes;
        private bool temPosicaoAntes;

        private void LateUpdate()
        {
            if (!medindo || navio == null || navio.Encerrado) return;
            if (ilhaTematica && SistemaIlhas.IlhaCarregada(out Vector3 centro, out _)) centroIlha = centro;
            else if (!ilhaTematica && Partida.Instancia != null) centroIlha = Partida.Instancia.Estado.posicaoIlha;

            Vector3 posicao = navio.transform.position;
            float distancia = Plano(posicao - centroIlha);
            float folga = distancia - raioCosta - navio.RaioCasco;
            quadros++;
            menorDistancia = Mathf.Min(menorDistancia, distancia);
            menorFolga = Mathf.Min(menorFolga, folga);
            if (folga < -0.05f) penetracoes++;
            menorJangada = Mathf.Min(menorJangada, Plano(posicao - jangada.CentroMundo));
            // Um salto visível do navio de um quadro para o outro também é defeito (a trava não pode "teleportar" o casco).
            if (temPosicaoAntes) maiorSalto = Mathf.Max(maiorSalto, Plano(posicao - posicaoAntes) / Mathf.Max(Time.deltaTime, 1f / 120f));
            posicaoAntes = posicao;
            temPosicaoAntes = true;
        }

        private static float Plano(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            string cenario = System.Environment.GetEnvironmentVariable("JOGO_ILHA_NAVIO");
            if (string.IsNullOrEmpty(cenario)) cenario = "comum";
            int tier = int.TryParse(System.Environment.GetEnvironmentVariable("JOGO_TIER_NAVIO"), out int lido) ? Mathf.Clamp(lido, 1, 2) : 1;
            relatorio.AppendLine($"Prova do navio com ilha — {cenario}, tier {tier} — {System.DateTime.Now:dd/MM/yyyy HH:mm}");

            Partida partida = Partida.Instancia;
            float espera = 15f;
            while ((partida == null || DiretorEncontros.Instancia == null) && espera > 0f)
            {
                espera -= Time.deltaTime;
                yield return null;
                partida = Partida.Instancia;
            }
            if (partida == null || DiretorEncontros.Instancia == null || partida.Jangada == null) { Fim(false, "faltou Partida, Jangada ou DiretorEncontros"); yield break; }
            jangada = partida.Jangada;
            partida.Invencivel = true;
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null) tempestade.Definir(0f, imediato: true);
            FlutuacaoJangada flutuacao = jangada.GetComponent<FlutuacaoJangada>();
            if (flutuacao != null) flutuacao.Ancorada = true; // a jangada fica parada: só o navio se move

            bool encostada = cenario == "encostada";
            ilhaTematica = cenario != "comum" && !encostada;
            if (ilhaTematica)
            {
                // A ilha comum fica longe, para não ajudar nem atrapalhar.
                Posicionar(partida, jangada.CentroMundo + Vector3.back * 900f);
                if (SistemaIlhas.Instancia == null || !SistemaIlhas.Instancia.TrazerParaPerto(cenario)) { Fim(false, "não consegui trazer a ilha " + cenario); yield break; }
                espera = 60f;
                while (!SistemaIlhas.IlhaCarregada(out centroIlha, out _) && espera > 0f) { espera -= Time.deltaTime; yield return null; }
                if (espera <= 0f) { Fim(false, "a ilha não carregou"); yield break; }
            }
            else
            {
                // Encostada: a borda da jangada fica dentro da água rasa. No meio do caminho: fora da zona de exclusão.
                raioCosta = MascaraCosta.Carregar("comum").raioCosta;
                Vector3 lado = new Vector3(0.8f, 0f, 0.6f);
                Posicionar(partida, jangada.CentroMundo + lado * (encostada ? raioCosta + 12f : raioCosta + ZonaIlha.Margem + 22f));
                centroIlha = partida.Estado.posicaoIlha;
            }
            MascaraCosta mascara = MascaraCosta.Carregar(ilhaTematica ? cenario : "comum");
            if (mascara == null || mascara.raioCosta <= 0f) { Fim(false, "a máscara da costa não tem raioCosta"); yield break; }
            raioCosta = mascara.raioCosta;
            relatorio.AppendLine($"ilha a {Plano(jangada.CentroMundo - centroIlha):0} m da jangada, raio da costa {raioCosta:0.0} m");

            DiretorEncontros diretor = DiretorEncontros.Instancia;
            espera = 5f;
            while (diretor.NavioAtivo != null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            if (encostada) diretor.ForcarNavioAgora(tier); // o navio escolhe sozinho: precisa vir pelo mar
            else
            {
                Vector3 alem = centroIlha - jangada.CentroMundo;
                alem.y = 0f;
                Vector3 origem = centroIlha + alem.normalized * (raioCosta + ZonaIlha.Margem + 30f);
                origem.y = 0f;
                if (!diretor.ForcarNavioEm(origem, tier)) { Fim(false, "o navio não surgiu"); yield break; }
            }
            yield return null;
            navio = diretor.NavioAtivo;
            if (navio == null) { Fim(false, "o navio não surgiu"); yield break; }
            Vector3 entrada = navio.transform.position;
            bool cruza = RotaIlha.RetaCruza(new Vector2(entrada.x, entrada.z), new Vector2(jangada.CentroMundo.x, jangada.CentroMundo.z),
                new Vector2(centroIlha.x, centroIlha.z), raioCosta);
            relatorio.AppendLine($"navio surgiu a {Plano(entrada - jangada.CentroMundo):0} m; casco de {navio.RaioCasco:0.0} m de raio; " +
                                 $"a reta até a jangada {(cruza ? "cruza" : "não cruza")} a ilha");
            bool cenarioCerto = encostada ? !cruza : cruza;
            medindo = true;

            // Aproximação até o combate.
            float inicio = Time.time;
            while (navio != null && navio.EstadoAtual != EstadoNavio.Combate && Time.time - inicio < 150f) yield return null;
            bool chegou = navio != null && navio.EstadoAtual == EstadoNavio.Combate;
            relatorio.AppendLine($"chegou ao combate: {(chegou ? "SIM" : "NÃO")} em {Time.time - inicio:0} s");
            yield return new WaitForSeconds(45f); // volta da jangada com a ilha perto

            // Rendição: encosta na jangada (encostada na ilha, pode não ter espaço; o que não pode é invadir a costa).
            if (navio != null) diretor.RenderNavioAtivo();
            inicio = Time.time;
            while (navio != null && navio.EstadoAtual != EstadoNavio.Abordavel && Time.time - inicio < 120f) yield return null;
            bool encostou = navio != null && navio.EstadoAtual == EstadoNavio.Abordavel;
            relatorio.AppendLine($"rendido e encostado para abordar: {(encostou ? "SIM" : "NÃO")} em {Time.time - inicio:0} s");
            yield return new WaitForSeconds(5f);
            medindo = false;

            bool longe = penetracoes == 0 && menorFolga >= -0.05f;
            bool suave = maiorSalto < 25f; // velocidade de fuga 7,5 m/s + folga para o balanço das ondas
            relatorio.AppendLine($"{quadros} quadros medidos: menor distância do centro da ilha {menorDistancia:0.0} m (costa {raioCosta:0.0} m)");
            relatorio.AppendLine($"menor folga entre o casco e a costa: {menorFolga:0.0} m; penetrações: {penetracoes} → {(longe ? "OK" : "FALHOU")}");
            relatorio.AppendLine($"menor distância até o centro da jangada: {menorJangada:0.0} m; maior velocidade vista {maiorSalto:0.0} m/s → {(suave ? "OK" : "FALHOU: salto")}");
            bool tudo = cenarioCerto && chegou && longe && suave && (encostou || encostada);
            if (!cenarioCerto) relatorio.AppendLine("CENÁRIO ERRADO: " + (encostada ? "o navio entrou por cima da ilha" : "a ilha não ficou no meio do caminho"));
            Fim(tudo, tudo ? "o navio contorna a ilha" : "ver o relatório");
        }

        private static void Posicionar(Partida partida, Vector3 posicao)
        {
            Ilha ilha = FindAnyObjectByType<Ilha>();
            if (ilha != null) ilha.Posicionar(posicao, new List<string>());
            partida.Estado.posicaoIlha = new Vector3(posicao.x, 0f, posicao.z);
            partida.Estado.ilhaPosicionada = true;
        }

        private void Fim(bool ok, string mensagem)
        {
            medindo = false;
            relatorio.AppendLine((ok ? "TUDO CERTO: " : "FALHOU: ") + mensagem);
            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(Path.Combine(PastaLogs, "prova-navio-ilha.txt"), relatorio.ToString(), Encoding.UTF8);
            Debug.Log("[ProvaNavioIlha] " + relatorio);
            Terminar(ok, mensagem);
        }
    }
}
