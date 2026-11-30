using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Qual ferramenta está na mão: gancho (sempre), vara de pesca e lança (quando o
    /// jogador tem o item). O botão principal faz a ação da ferramenta escolhida.
    /// </summary>
    [DefaultExecutionOrder(55)]
    public class FerramentasJogador : MonoBehaviour
    {
        /// <summary>Ordem na barra. O id é o mesmo do item (o gancho não precisa de item).</summary>
        public static string[] Todas => BancoItens.Equipaveis;

        /// <summary>Filho vazio dos prefabs de item (A7d, MontarItensMao) que marca onde a mão segura.</summary>
        public const string NomePega = "Pega";

        [SerializeField] private GanchoJogador gancho;
        [SerializeField] private PescaJogador pesca;
        [SerializeField] private Transform mao;

        private readonly Dictionary<string, GameObject> modelos = new Dictionary<string, GameObject>();
        private bool guardadaParaNadar;

        public string Selecionada { get; private set; } = "gancho";
        public Jogo.Combate.Arma Combate { get; private set; }
        public Transform PontoDaFerramenta(string id, string ponto = null) => modelos.TryGetValue(id, out var modelo) && modelo != null
            ? (string.IsNullOrEmpty(ponto) ? modelo.transform : modelo.transform.Find(ponto)) : null;

        public AcaoPrincipal Acao => Combate != null && Combate.Canhao != null ? AcaoPrincipal.Nenhuma : BancoItens.Item(Selecionada)?.acaoPrincipal ?? AcaoPrincipal.Nenhuma;
        private void Awake()
        {
            if (gancho == null) gancho = GetComponent<GanchoJogador>();
            if (pesca == null) pesca = GetComponent<PescaJogador>();
            if (mao == null)
            {
                Camera camera = GetComponentInChildren<Camera>();
                if (camera != null)
                {
                    var animacao = camera.GetComponentInChildren<AnimacaoMao>(true);
                    if (animacao != null) mao = animacao.transform;
                    else mao = camera.transform.Find("Mao");
                }
            }
            if (mao != null)
            {
                foreach (string id in Todas)
                {
                    GameObject modelo = FabricaVisual.CriarFerramenta(id, mao);
                    EncaixarNaMao(modelo);
                    modelos[id] = modelo;
                }
            }
            AtualizarModelo();
            if (!TryGetComponent<Jogo.Combate.Arma>(out var combate)) combate = gameObject.AddComponent<Jogo.Combate.Arma>();
            Combate = combate;
        }

        public bool Disponivel(string id)
        {
            var item = BancoItens.Item(id);
            if (item == null || !item.equipavel) return false;
            if (item.sempreDisponivel) return true;
            Partida partida = Partida.Instancia;
            return partida != null && partida.Inventario.Tem(id);
        }

        public void Selecionar(string id)
        {
            if (id == Selecionada || !Disponivel(id)) return;
            CancelarAcao();
            if (Combate != null) Combate.SairDoCanhao();
            Selecionada = id;
            AtualizarModelo();
        }

        public void CancelarAcao()
        {
            if (Combate != null) Combate.Cancelar();
            if (gancho != null) gancho.Cancelar();
            if (pesca != null) pesca.Cancelar();
            Entrada.CancelarAcaoPrincipal();
        }
        private void OnDisable() => CancelarAcao();
        private bool bloqueadaAntes;
        private void Update()
        {
            bool bloqueada = Entrada.AcaoBloqueada;
            if (bloqueada && !bloqueadaAntes) CancelarAcao();
            bloqueadaAntes = bloqueada;
            // Perdeu a ferramenta (usou na receita, etc.): volta para o gancho.
            if (!Disponivel(Selecionada)) Selecionar("gancho");
            AtualizarModelo();
        }

        private void AtualizarModelo()
        {
            foreach (KeyValuePair<string, GameObject> par in modelos)
            {
                bool visivel = !guardadaParaNadar && par.Key == Selecionada && (Combate == null || Combate.Canhao == null);
                // Com o gancho ou a linha lançados, a mão fica vazia.
                if (visivel && Acao == AcaoPrincipal.Gancho && gancho != null && gancho.Fora) visivel = false;
                if (par.Value.activeSelf != visivel) par.Value.SetActive(visivel);
            }
        }

        /// <summary>
        /// A7d: os prefabs de item ficam na pose do chão e trazem o filho "Pega" (origem = onde a mão segura,
        /// +Y = cabeça da ferramenta, escala = multiplicador da escala da mão). A raiz é reposicionada uma vez,
        /// no Awake, para a Pega cair na origem de Mao com o giro e a escala que a FabricaVisual já deu, o mesmo
        /// encaixe que os braços usam. Sem Pega, conserva o pivô original. O ajuste de tamanho é só visual.
        /// </summary>
        public static void EncaixarNaMao(GameObject modelo)
        {
            if (modelo == null) return;
            Transform raiz = modelo.transform;
            Transform pega = raiz.Find(NomePega);
            if (pega != null)
            {
                CalcularEncaixe(raiz.localRotation, raiz.localScale.x, pega.localPosition, pega.localRotation, pega.localScale.x,
                    out Vector3 posicao, out Quaternion giro, out float escala);
                raiz.localScale = Vector3.one * escala;
                raiz.SetLocalPositionAndRotation(posicao, giro);
            }
            AjustarLimitesNaMao(raiz);
        }

        // Executado uma vez por item no Awake. Os oito cantos de CADA malha ficam no volume livre da tela
        // (ProjecaoMao). O halo da tocha não conta: é só um brilho suave desenhado atrás da HUD.
        // Não altera o prefab usado no chão/projéteis.
        private static void AjustarLimitesNaMao(Transform raiz)
        {
            float alta = 1f, baixa = 1f;
            foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro.sharedMesh == null || filtro.TryGetComponent(out Jogo.Mundo.Caverna.HaloTochaBillboard _)) continue;
                Bounds b = filtro.sharedMesh.bounds;
                Matrix4x4 matriz = raiz.parent.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 canto = b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 ponto = ProjecaoMao.GiroRepouso * matriz.MultiplyPoint3x4(canto);
                    alta = ProjecaoMao.LimitarEscala(ponto, alta, ProjecaoMao.ZonaAlta);
                    baixa = ProjecaoMao.LimitarEscala(ponto, baixa, ProjecaoMao.ZonaBaixa);
                }
            }
            float fator = Mathf.Max(alta, baixa);
            if (fator >= 1f) return;
            // Pequena folga numérica nas bordas; escala ao redor da Pega, mantendo o cabo na palma.
            fator *= .995f;
            raiz.localPosition *= fator;
            raiz.localScale *= fator;
        }

        /// <summary>
        /// Conta pura do encaixe (testada em ItensMaoTestes): pose local da raiz para que a Pega (pose dada no
        /// espaço da raiz) fique na origem do encaixe com o giro <paramref name="giroMao"/>.
        /// </summary>
        public static void CalcularEncaixe(Quaternion giroMao, float escalaMao, Vector3 posicaoPega, Quaternion giroPega,
            float escalaPega, out Vector3 posicao, out Quaternion giro, out float escala)
        {
            escala = escalaMao * escalaPega;
            giro = giroMao * Quaternion.Inverse(giroPega);
            posicao = -(giro * (posicaoPega * escala));
        }

        /// <summary>Só guarda o visual durante a braçada; seleção, carga e pontos da arma permanecem intactos.</summary>
        public void GuardarParaNadar(bool guardar)
        {
            if (guardadaParaNadar == guardar) return;
            guardadaParaNadar = guardar;
            AtualizarModelo();
        }
    }
}
