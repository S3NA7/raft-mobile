using System.Collections;
using System.IO;
using System.Text;
using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Prova do "pronto quando" da E6 (GDD seção 25): dá pra matar o tubarão com CADA arma e o canhão da
    /// jangada acerta um alvo de teste a 40 m. Roda no Play pelo editor (ferramentas\provar-combate.ps1), com
    /// toques simulados na Entrada (como o jogador faria) e a cabeça mirando no alvo. Relatório em
    /// Logs\prova-combate.txt.
    /// </summary>
    [DefaultExecutionOrder(70)] // depois da EntradaJogador (-150) e antes da Arma (75): os toques valem neste quadro
    public class ProvaCombate : TarefaDePlay
    {
        private const float TempoPorArma = 40f;

        private JogadorControle jogador;
        private Transform mirarEm;
        private Vector3 desvioMira;
        private float elevacao; // graus acima da linha reta (canhão)
        private enum Toque { Nada, Golpe, Carregar, Soltar }
        private Toque toque;
        private bool carregando; // já apertou neste carregamento (só o 1º quadro conta como "apertou")

        private void Update()
        {
            if (jogador == null || mirarEm == null || jogador.Cabeca == null) return;
            Vector3 direcao = mirarEm.position + desvioMira - jogador.Cabeca.position;
            if (direcao.sqrMagnitude < 0.01f) return;
            Quaternion olhar = Quaternion.LookRotation(direcao);
            if (elevacao != 0f) olhar = olhar * Quaternion.Euler(-elevacao, 0f, 0f);
            jogador.Cabeca.rotation = olhar;

            Entrada.AcaoPrincipalApertou = toque == Toque.Golpe || (toque == Toque.Carregar && !carregando);
            Entrada.AcaoPrincipalSegurando = toque == Toque.Carregar;
            Entrada.AcaoPrincipalSoltou = toque == Toque.Soltar;
            carregando = toque == Toque.Carregar;
            if (toque == Toque.Golpe || toque == Toque.Soltar) toque = Toque.Nada; // um quadro só
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            Partida partida = Partida.Instancia;
            Jangada jangada = FindAnyObjectByType<Jangada>();
            Tubarao tubarao = FindAnyObjectByType<Tubarao>();
            jogador = FindAnyObjectByType<JogadorControle>();
            FerramentasJogador ferramentas = jogador != null ? jogador.GetComponent<FerramentasJogador>() : null;
            Arma arma = jogador != null ? jogador.GetComponent<Arma>() : null;
            if (partida == null || jangada == null || tubarao == null || ferramentas == null || arma == null || ConfiguracaoCombate.Atual == null)
            {
                Terminar(false, "faltou Partida, Jangada, Tubarão, Ferramentas, Arma ou ConfiguracaoCombate (rode MontarCombate)");
                yield break;
            }

            partida.Invencivel = true;
            if (partida.Flutuacao != null) partida.Flutuacao.Ancorada = true; // o jogador congelado não pode ficar para trás
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null) { tempestade.Relampagos = false; tempestade.Definir(0f, imediato: true); }
            foreach (Transform filho in jangada.transform)
                if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(false);
            partida.Dar("lanca", 1); partida.Dar("espada_sucata", 1); partida.Dar("arco", 1); partida.Dar("besta", 1);
            partida.Dar("flecha", 60); partida.Dar("virote", 60); partida.Dar("bala_canhao", 30);

            // Jogador na borda -X da jangada, olhando para fora.
            Vector2Int borda = CelulaDaBorda(jangada, out Vector3 paraFora);
            Vector3 pesLocal = jangada.PosicaoLocal(borda) + jangada.transform.InverseTransformDirection(paraFora) * (jangada.TamanhoCelula * 0.35f);
            jogador.Teleportar(jangada.transform.TransformPoint(pesLocal), Quaternion.LookRotation(paraFora).eulerAngles.y);
            yield return null;
            jogador.enabled = false; // a prova mira a cabeça; o resto da física fica parado

            var relatorio = new StringBuilder();
            relatorio.AppendLine("Prova de combate E6 — " + System.DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            bool tudo = true;
            string[] armas = { "lanca", "espada_sucata", "arco", "besta" };
            int acertos = 0;
            System.Action<AlvoCombate> contar = _ => acertos++;
            arma.Acertou += contar;
            foreach (string id in armas)
            {
                ArmaDefinicao d = Definicao(id);
                if (d == null) { relatorio.AppendLine($"{id}: SEM DEFINIÇÃO"); tudo = false; continue; }
                yield return Renascer(partida, tubarao);
                bool distancia = d.tipo != TipoArma.CorpoACorpo;
                // Corpo a corpo: onde ele fica mordendo a borda (~1,3 m para fora, logo abaixo da água).
                PosicionarTubarao(tubarao, jogador.transform.position + paraFora * (distancia ? 12f : 1.3f));
                ferramentas.Selecionar(id);
                yield return null;
                if (ferramentas.Selecionada != id) { relatorio.AppendLine($"{id}: NÃO deu para equipar"); tudo = false; continue; }
                acertos = 0;
                mirarEm = tubarao.transform;
                desvioMira = Vector3.zero;
                elevacao = 0f;
                float inicio = Time.time;
                while (tubarao.Vivo && Time.time - inicio < TempoPorArma)
                {
                    if (distancia)
                    {
                        toque = Toque.Carregar;
                        yield return new WaitForSeconds(d.cargaCompleta + 0.05f);
                        toque = Toque.Soltar;
                        yield return new WaitForSeconds(Mathf.Max(d.cadencia, 0.3f) + 0.6f); // a flecha voa
                    }
                    else
                    {
                        toque = Toque.Golpe;
                        yield return new WaitForSeconds(d.cadencia + 0.1f);
                    }
                }
                toque = Toque.Nada;
                bool matou = !tubarao.Vivo;
                tudo &= matou;
                relatorio.AppendLine($"{id}: {(matou ? "MATOU" : "NÃO MATOU")} o tubarão em {Time.time - inicio:0.0} s com {acertos} acerto(s) (dano {d.dano:0}, alcance {d.alcance:0.0} m)");
                Debug.Log($"[ProvaCombate] {id}: {(matou ? "matou" : "não matou")}, {acertos} acerto(s)");
            }
            mirarEm = null;
            arma.Acertou -= contar;

            // Canhão: estação na borda, alvo a 40 m na altura do cano.
            yield return ProvarCanhao(partida, jangada, arma, borda, paraFora, relatorio, ok => tudo &= ok);

            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(Path.Combine(PastaLogs, "prova-combate.txt"), relatorio.ToString(), new UTF8Encoding(false));
            Terminar(tudo, relatorio.ToString().TrimEnd().Replace("\n", " | "));
        }

        private IEnumerator ProvarCanhao(Partida partida, Jangada jangada, Arma arma, Vector2Int borda, Vector3 paraFora,
            StringBuilder relatorio, System.Action<bool> resultado)
        {
            ConfiguracaoCombate config = ConfiguracaoCombate.Atual;
            ArmaDefinicao d = Definicao("canhao");
            CanhaoJangada canhao = FindAnyObjectByType<CanhaoJangada>();
            if (canhao == null)
            {
                // Tenta as 4 direções na célula da borda (a estação precisa olhar para a água).
                for (int giro = 0; giro < 4 && canhao == null; giro++)
                {
                    if (jangada.AdicionarEstacao(borda, "canhao", giro * 90f))
                    {
                        yield return null;
                        canhao = FindAnyObjectByType<CanhaoJangada>();
                    }
                }
            }
            if (canhao == null || d == null || config.prefabAlvoTeste == null)
            {
                relatorio.AppendLine($"canhao: NÃO deu para montar (estação {(canhao != null ? "ok" : "faltando")}, definição {(d != null ? "ok" : "faltando")}, alvo {(config.prefabAlvoTeste != null ? "ok" : "faltando")})");
                resultado(false);
                yield break;
            }
            yield return null; // Start do canhão acha o operador

            jogador.enabled = true;
            Vector3 pertoLocal = jangada.transform.InverseTransformPoint(canhao.transform.position) - jangada.transform.InverseTransformDirection(paraFora) * 0.9f;
            pertoLocal.y = 0f;
            jogador.Teleportar(jangada.transform.TransformPoint(pertoLocal), Quaternion.LookRotation(paraFora).eulerAngles.y);
            yield return null;
            jogador.enabled = false;
            arma.Assumir(canhao);
            yield return null;
            if (arma.Canhao != canhao)
            {
                relatorio.AppendLine("canhao: o jogador não conseguiu operar o canhão (longe ou fora da jangada)");
                resultado(false);
                yield break;
            }

            Vector3 frente = Vector3.ProjectOnPlane(canhao.Cano.forward, Vector3.up).normalized;
            if (frente.sqrMagnitude < 0.1f) frente = paraFora;
            GameObject alvo = Instantiate(config.prefabAlvoTeste, canhao.Cano.position + frente * config.distanciaAlvoTeste, Quaternion.LookRotation(-frente));
            Vida vidaAlvo = alvo.GetComponentInChildren<Vida>();
            yield return null;
            float vidaAntes = vidaAlvo != null ? vidaAlvo.Atual : 0f;

            // Elevação balística para 40 m (a mira assistida ajusta o resto).
            float g = Mathf.Max(0.01f, d.gravidade);
            float seno = Mathf.Clamp(g * config.distanciaAlvoTeste / (d.velocidade * d.velocidade), -1f, 1f);
            elevacao = 0.5f * Mathf.Asin(seno) * Mathf.Rad2Deg;
            mirarEm = alvo.transform;
            desvioMira = Vector3.up * 0.8f;
            bool acertou = false;
            int tiros = 0;
            float inicio = Time.time;
            while (!acertou && tiros < 6 && Time.time - inicio < 30f)
            {
                yield return new WaitForSeconds(0.4f); // a articulação gira até a mira
                toque = Toque.Golpe;
                tiros++;
                float voo = Time.time;
                while (Time.time - voo < 3.5f && !acertou)
                {
                    acertou = vidaAlvo != null && vidaAlvo.Atual < vidaAntes - 0.01f;
                    yield return null;
                }
                yield return new WaitForSeconds(Mathf.Max(0f, d.cadencia - 3.5f));
            }
            mirarEm = null;
            elevacao = 0f;
            relatorio.AppendLine($"canhao: {(acertou ? "ACERTOU" : "NÃO ACERTOU")} o alvo a {config.distanciaAlvoTeste:0} m em {tiros} tiro(s) (elevação {0.5f * Mathf.Asin(seno) * Mathf.Rad2Deg:0.0}°)");
            arma.SairDoCanhao();
            Destroy(alvo);
            resultado(acertou);
        }

        private static ArmaDefinicao Definicao(string id)
        {
            foreach (ArmaDefinicao d in ConfiguracaoCombate.Atual.armas)
                if (d != null && d.itemId == id) return d;
            return null;
        }

        private static Vector2Int CelulaDaBorda(Jangada jangada, out Vector3 paraFora)
        {
            // Borda ESQUERDA (-X): na cena de estresse as estações ficam na borda direita.
            Vector2Int melhor = default;
            int menorX = int.MaxValue;
            foreach (CelulaJangada c in jangada.Dados.celulas)
            {
                if (c.x < menorX || (c.x == menorX && Mathf.Abs(c.z) < Mathf.Abs(melhor.y)))
                {
                    menorX = c.x;
                    melhor = new Vector2Int(c.x, c.z);
                }
            }
            paraFora = -jangada.transform.right;
            paraFora.y = 0f;
            paraFora.Normalize();
            return melhor;
        }

        private static IEnumerator Renascer(Partida partida, Tubarao tubarao)
        {
            tubarao.enabled = true;
            if (!tubarao.Vivo) partida.Estado.tubaraoRenasceEm = partida.Estado.tempoDeJogo;
            float espera = 5f;
            while (!tubarao.Vivo && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            yield return null;
        }

        /// <summary>Tubarão parado na superfície, de frente para a jangada (sem nadar: só a prova de dano).</summary>
        private static void PosicionarTubarao(Tubarao tubarao, Vector3 ponto)
        {
            tubarao.enabled = false;
            if (Ondas.Instancia != null) ponto.y = Ondas.Instancia.AlturaEm(ponto) - 0.35f;
            tubarao.transform.position = ponto;
            Physics.SyncTransforms();
        }
    }
}
