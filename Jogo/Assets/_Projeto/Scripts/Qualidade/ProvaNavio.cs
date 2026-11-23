using System.Collections;
using System.IO;
using System.Text;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Interacao;
using Jogo.Inimigos.Piratas;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Profiling;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Prova do "pronto quando" da E9 (GDD seção 25): o jogador vence, aborda, anda no convés com ondas grandes
    /// SEM escorregar nem atravessar e saqueia; o navio afunda e a memória volta ao normal. Roda no Play pelo
    /// editor (ferramentas\provar-navio.ps1). Relatório em Logs\prova-navio.txt.
    /// </summary>
    [DefaultExecutionOrder(10)] // depois da EntradaJogador (-150), antes do JogadorControle (50)
    public class ProvaNavio : TarefaDePlay
    {
        private Vector2 mover;

        private void Update()
        {
            if (mover != Vector2.zero) Entrada.Mover = mover;
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            var rel = new StringBuilder();
            rel.AppendLine("Prova do navio E9 — " + System.DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            Partida partida = Partida.Instancia;
            DiretorEncontros diretor = DiretorEncontros.Instancia;
            float espera = 10f;
            while (diretor == null && espera > 0f) { espera -= Time.deltaTime; yield return null; diretor = DiretorEncontros.Instancia; }
            if (partida == null || partida.Jogador == null || diretor == null) { Terminar(false, "faltou Partida, Jogador ou DiretorEncontros"); yield break; }
            JogadorControle jogador = partida.Jogador;
            partida.Invencivel = true;

            var progressao = Jogo.Progressao.SistemaProgressao.Instancia;
            for (int i = 0; i < 40 && progressao != null && progressao.Nivel < 6; i++)
                progressao.GanharXP("prova", Mathf.Max(1, progressao.XPProximoNivel - progressao.XP));

            // Ondas grandes: a tempestade forte da cena de estresse (pior caso para andar no convés).
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null) { tempestade.Relampagos = false; tempestade.Definir(1f, imediato: true); }

            System.GC.Collect();
            yield return null;
            long memoriaAntes = Profiler.GetTotalAllocatedMemoryLong();

            diretor.ForcarNavioAgora();
            espera = 10f;
            while (diretor.NavioAtivo == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            NavioPirata navio = diretor.NavioAtivo;
            if (navio == null) { Terminar(false, "o navio não surgiu (ForcarNavioAgora)"); yield break; }
            rel.AppendLine($"surgiu a {Vector3.Distance(navio.transform.position, partida.Jangada.transform.position):0} m da jangada, estado {navio.EstadoAtual}");

            yield return new WaitForSeconds(3f);
            diretor.RenderNavioAtivo();
            float inicio = Time.time;
            while (navio != null && navio.EstadoAtual != EstadoNavio.Abordavel && Time.time - inicio < 150f) yield return null;
            bool abordavel = navio != null && navio.EstadoAtual == EstadoNavio.Abordavel;
            rel.AppendLine($"rendido → abordável: {(abordavel ? "SIM" : "NÃO")} em {Time.time - inicio:0} s (estado {(navio != null ? navio.EstadoAtual.ToString() : "sumiu")})");
            if (!abordavel) { Fim(rel, false); yield break; }

            // Abordar pela prancha (Usar "Atravessar").
            var contexto = new ContextoInteracao(partida, null);
            PontoPrancha ponto = FindAnyObjectByType<PontoPrancha>();
            bool abordou = ponto != null && ponto.PodeInteragir(contexto) && ponto.Interagir(contexto) == ResultadoInteracao.Concluida;
            yield return null;
            abordou &= jogador.NaPlataforma && ReferenceEquals(jogador.Plataforma, navio.Plataforma);
            rel.AppendLine($"abordou pela prancha: {(abordou ? "SIM" : "NÃO")}");
            if (!abordou) { Fim(rel, false); yield break; }

            // Parado 6 s com ondas grandes: a posição local não pode mudar (não escorrega).
            Vector3 parado = jogador.PosicaoLocalNaPlataforma;
            float abaixoDoPiso = 0f;
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                abaixoDoPiso = Mathf.Max(abaixoDoPiso, AbaixoDoPiso(jogador, navio));
                yield return null;
            }
            float escorregou = new Vector2(jogador.PosicaoLocalNaPlataforma.x - parado.x, jogador.PosicaoLocalNaPlataforma.z - parado.z).magnitude;
            bool semEscorregar = escorregou < 0.02f && jogador.NaPlataforma;
            rel.AppendLine($"parado 6 s no convés: escorregou {escorregou * 100f:0.0} cm → {(semEscorregar ? "OK" : "FALHOU")}");

            // Andando 12 s em várias direções (frente, trás, lados): nunca abaixo do piso, nunca cai na água.
            Vector2[] direcoes = { Vector2.up, Vector2.down, Vector2.right, Vector2.left };
            bool caiu = false;
            for (int d = 0; d < direcoes.Length; d++)
            {
                mover = direcoes[d];
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    if (!jogador.NaPlataforma) caiu = true;
                    else abaixoDoPiso = Mathf.Max(abaixoDoPiso, AbaixoDoPiso(jogador, navio));
                    yield return null;
                }
            }
            mover = Vector2.zero;
            bool semAtravessar = abaixoDoPiso < 0.01f && !caiu;
            rel.AppendLine($"andando 12 s (amuradas seguram): {(caiu ? "CAIU" : "ficou no convés")}, pior afundada no piso {abaixoDoPiso * 100f:0.0} cm → {(semAtravessar ? "OK" : "FALHOU")}");

            // Saquear tudo.
            int saqueados = 0, total = 0;
            ContainerSaqueNavio[] containers = navio.GetComponentsInChildren<ContainerSaqueNavio>(true);
            foreach (ContainerSaqueNavio c in containers)
            {
                total++;
                if (c.PodeInteragir(contexto) && c.Interagir(contexto) == ResultadoInteracao.Concluida) saqueados++;
                yield return null;
            }
            bool saqueou = total > 0 && saqueados == total;
            rel.AppendLine($"saqueou {saqueados}/{total} → {(saqueou ? "OK" : "FALHOU")}");

            // Afunda e some; o jogador volta para a água/jangada sem ficar preso.
            IPlataforma conves = navio.Plataforma;
            inicio = Time.time;
            while (diretor.NavioAtivo != null && Time.time - inicio < 40f) yield return null;
            bool sumiu = diretor.NavioAtivo == null;
            yield return new WaitForSeconds(1f);
            bool jogadorLivre = !jogador.NaPlataforma || !ReferenceEquals(jogador.Plataforma, conves);
            rel.AppendLine($"afundou e sumiu: {(sumiu ? "SIM" : "NÃO")} em {Time.time - inicio:0} s; jogador fora do navio: {(jogadorLivre ? "SIM" : "NÃO")}");

            // Memória: o 1º navio carrega o prefab e enche os pools (fica, de propósito). Volta ao normal =
            // um 2º navio inteiro (surgir, render, saquear, afundar) não deixa nada a mais.
            yield return Limpar();
            long memoriaUm = Profiler.GetTotalAllocatedMemoryLong();
            rel.AppendLine($"memória do 1º navio (prefab + pools, uma vez só): {(memoriaUm - memoriaAntes) / 1048576f:+0.0;-0.0} MB");
            diretor.ForcarNavioAgora();
            espera = 10f;
            while (diretor.NavioAtivo == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            NavioPirata segundo = diretor.NavioAtivo;
            bool segundoOk = segundo != null;
            if (segundoOk)
            {
                yield return new WaitForSeconds(2f);
                diretor.RenderNavioAtivo();
                inicio = Time.time;
                while (segundo != null && !segundo.PodeSaquear && Time.time - inicio < 60f) yield return null;
                foreach (ContainerSaqueNavio c in segundo.GetComponentsInChildren<ContainerSaqueNavio>(true))
                {
                    if (c.PodeInteragir(contexto)) c.Interagir(contexto);
                    yield return null;
                }
                inicio = Time.time;
                while (diretor.NavioAtivo != null && Time.time - inicio < 40f) yield return null;
                segundoOk = diretor.NavioAtivo == null;
            }
            yield return Limpar();
            long memoriaDois = Profiler.GetTotalAllocatedMemoryLong();
            float diferencaMb = (memoriaDois - memoriaUm) / (1024f * 1024f);
            bool memoriaOk = segundoOk && diferencaMb < 2f;
            rel.AppendLine($"2º navio completo: {(segundoOk ? "sumiu" : "NÃO sumiu")}; memória {memoriaUm / 1048576f:0.0} → {memoriaDois / 1048576f:0.0} MB ({diferencaMb:+0.0;-0.0} MB) → {(memoriaOk ? "OK (volta ao normal)" : "FALHOU")}");

            Fim(rel, semEscorregar && semAtravessar && saqueou && sumiu && jogadorLivre && memoriaOk);
        }

        private static IEnumerator Limpar()
        {
            yield return new WaitForSeconds(1f);
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();
            yield return null;
        }

        /// <summary>Quanto os pés estão ABAIXO do piso do convés neste quadro (0 = em cima ou acima).</summary>
        private static float AbaixoDoPiso(JogadorControle jogador, NavioPirata navio)
        {
            if (navio == null || navio.Plataforma == null || !jogador.NaPlataforma) return 0f;
            Vector3 local = navio.Plataforma.Referencia.InverseTransformPoint(jogador.transform.position);
            if (!navio.Plataforma.PisoEm(local + Vector3.up * 0.4f, out float piso)) return 0f;
            return Mathf.Max(0f, piso - local.y);
        }

        private void Fim(StringBuilder rel, bool deuCerto)
        {
            mover = Vector2.zero;
            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(Path.Combine(PastaLogs, "prova-navio.txt"), rel.ToString(), new UTF8Encoding(false));
            Debug.Log("[ProvaNavio] " + rel.ToString().TrimEnd().Replace("\n", " | "));
            Terminar(deuCerto, rel.ToString().TrimEnd().Replace("\n", " | "));
        }
    }
}
