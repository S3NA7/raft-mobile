using System.Collections;
using Jogo.Core;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Estresse de ilha temática (E8+: "a cena de estresse da caverna está dentro do orçamento"). Só existe no
    /// APK gerado com <c>gerar-apk.ps1 -EstresseIlha &lt;bioma&gt;</c> (símbolo ESTRESSE_ILHA_&lt;BIOMA&gt;): a
    /// CenaEstresse traz a ilha para perto, põe o jogador no pior ponto (dentro da caverna, com a tocha acesa) e
    /// gira o olhar devagar, para a medição longa passar por todas as direções.
    /// </summary>
    [DefaultExecutionOrder(-100)] // depois da EntradaJogador (-150), antes do JogadorControle (50)
    public class EstresseIlha : MonoBehaviour
    {
#if ESTRESSE_ILHA_CAVERNA
        public static readonly string Bioma = "caverna";
#elif ESTRESSE_ILHA_SAVANA
        public static readonly string Bioma = "savana";
#elif ESTRESSE_ILHA_PIRATA
        public static readonly string Bioma = "pirata";
#elif ESTRESSE_ILHA_VULCAO
        public static readonly string Bioma = "vulcao";
#else
        public static readonly string Bioma = null;
#endif
        /// <summary>Objeto da cena da ilha onde o jogador fica (o primeiro que existir).</summary>
        private static readonly string[] PontosPreferidos = { "PontoEstresse", "AguaPoca", "Mecanismo", "EntradaCaverna" };
        private const float GiroPorSegundo = 9f; // uma volta a cada 40 s

        private bool girar;

        private void Update()
        {
            if (girar) Entrada.Olhar = new Vector2(GiroPorSegundo * Time.deltaTime, 0f);
        }

        private IEnumerator Start()
        {
            if (Bioma == null) yield break;
            Partida partida = Partida.Instancia;
            BiomaDefinicao def = Resources.Load<BiomaDefinicao>("Biomas/" + Bioma);
            var progressao = Jogo.Progressao.SistemaProgressao.Instancia;
            for (int i = 0; i < 40 && def != null && progressao != null && progressao.Nivel < def.nivelMinimo; i++)
                progressao.GanharXP("estresse", Mathf.Max(1, progressao.XPProximoNivel - progressao.XP));
            if (partida != null) partida.Invencivel = true;

            float espera = 10f;
            while (SistemaIlhas.Instancia == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            if (SistemaIlhas.Instancia == null || !SistemaIlhas.Instancia.TrazerParaPerto(Bioma))
            {
                Debug.LogError($"[EstresseIlha] não consegui trazer a ilha {Bioma}");
                yield break;
            }
            espera = 60f;
            Vector3 centro = default;
            float raio = 0f;
            while (espera > 0f && !SistemaIlhas.IlhaCarregada(out centro, out raio)) { espera -= Time.deltaTime; yield return null; }
            if (raio <= 0f) { Debug.LogError($"[EstresseIlha] a ilha {Bioma} não carregou em 60 s"); yield break; }
            espera = 20f;
            while (!SistemaIlhas.IlhaPronta && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(1f); // água e luz assentando

            Vector3 ponto = centro + Vector3.up * 3f;
            string achado = "centro";
            Scene cena = SceneManager.GetSceneByName(def.nomeCena);
            if (cena.IsValid())
            {
                GameObject[] raizes = cena.GetRootGameObjects();
                for (int p = 0; p < PontosPreferidos.Length && achado == "centro"; p++)
                    for (int r = 0; r < raizes.Length && achado == "centro"; r++)
                    {
                        Transform t = Buscar(raizes[r].transform, PontosPreferidos[p]);
                        if (t != null) { ponto = t.position + Vector3.up * 1.5f + t.right * 1.5f; achado = PontosPreferidos[p]; }
                    }
            }

            JogadorControle jogador = partida != null ? (JogadorControle)partida.Jogador : null;
            if (jogador != null)
            {
                jogador.Teleportar(ponto, 0f);
                partida.Dar("tocha", 1);
                var ferramentas = jogador.GetComponent<FerramentasJogador>();
                if (ferramentas != null) ferramentas.Selecionar("tocha");
            }
            girar = true;
            Debug.Log($"[EstresseIlha] {Bioma} carregada; jogador em {achado} {ponto} (raio da praia {raio:0} m)");
        }

        private static Transform Buscar(Transform raiz, string nome)
        {
            if (raiz.name == nome) return raiz;
            for (int i = 0; i < raiz.childCount; i++)
            {
                Transform achado = Buscar(raiz.GetChild(i), nome);
                if (achado != null) return achado;
            }
            return null;
        }
    }
}
