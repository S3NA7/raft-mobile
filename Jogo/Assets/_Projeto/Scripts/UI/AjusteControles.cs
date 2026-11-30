using Jogo.Core;
using UnityEngine;

namespace Jogo.UI
{
    /// <summary>
    /// Posição e tamanho dos controles de toque (V1-05), numa conta só. Vale para os botões e para as peças soltas que
    /// os acompanham (anel, munição, carga, aviso do Usar). Com tamanho 1 é exatamente o layout aprovado. Maiores, os
    /// botões se afastam entre si sem entrar na barra de itens. No modo canhoto, tudo é espelhado.
    /// </summary>
    public static class LayoutControles
    {
        /// <summary>Nome do objeto de cada controle, na ordem em que são ajustados.</summary>
        public static readonly string[] Nomes =
        {
            "Principal", "Usar", "Pular", "Joystick", "Trilho da carga", "Disponivel",
            "Anel Estado Principal", "Municao Principal", "Anel Usar", "Prompt Usar",
        };

        /// <summary>
        /// Posição a partir do canto de baixo, para o modo destro (x negativo = canto direito). A escala é 0 quando quem
        /// cuida dela é o próprio botão (os anéis copiam a escala dele).
        /// </summary>
        public static Vector2 Posicao(string nome, float tamanho, out float escala, out bool direita)
        {
            float t = tamanho, extra = tamanho - 1f;
            escala = t;
            direita = nome != "Joystick";
            var principal = new Vector2(-(52f - 40f * Mathf.Max(0f, extra) + 98f * t), 82f + 98f * t);
            var usar = new Vector2(-340f - 87f * extra, 125f - 40f * extra);
            switch (nome)
            {
                case "Principal": return principal;
                case "Usar": return usar;
                case "Pular": return new Vector2(-325f - 90f * extra, 305f + 125f * extra);
                case "Joystick": return new Vector2(85f + 125f * t, 80f + 125f * t);
                case "Trilho da carga": return principal + new Vector2(0f, -115f * t);
                case "Municao Principal": return principal + new Vector2(68f, 68f) * t;
                case "Disponivel": return usar + new Vector2(0f, -77f * t);
                case "Anel Estado Principal": escala = 0f; return principal;
                case "Anel Usar": escala = 0f; return usar;
                case "Prompt Usar": // a plaquinha de texto não cresce; só acompanha o botão
                    escala = 1f;
                    return usar + new Vector2(-12f - 95f * Mathf.Max(0f, extra), 64f * t + 29f);
                default:
                    escala = 1f;
                    return Vector2.zero;
            }
        }
    }

    /// <summary>
    /// Aplica <see cref="LayoutControles"/>, a opacidade e o modo canhoto aos controles da HUD assim que a configuração
    /// muda. As peças criadas depois (anel, munição, aviso) são ajustadas quando aparecem. Sem custo com tudo no lugar.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AjusteControles : MonoBehaviour
    {
        private const string NomeAreaOlhar = "Area de olhar";
        private readonly RectTransform[] controles = new RectTransform[LayoutControles.Nomes.Length];
        private RectTransform areaOlhar;
        private Transform dinamico;
        private int faltam = LayoutControles.Nomes.Length;
        private bool ligado;

        /// <summary>
        /// Começa a acompanhar as configurações. O aviso só é cancelado ao destruir: o componente se desliga quando acha
        /// todos os controles, e mesmo assim as mudanças precisam continuar valendo.
        /// </summary>
        public void Ligar()
        {
            if (!ligado) Configuracoes.Mudou += Aplicar;
            ligado = true;
            Aplicar();
        }

        private void OnDestroy()
        {
            if (ligado) Configuracoes.Mudou -= Aplicar;
        }

        private void LateUpdate()
        {
            if (faltam > 0) { if (Procurar()) Aplicar(); }
            else enabled = false;
        }

        /// <summary>Procura os controles que ainda não existiam. Devolve true se achou algum novo.</summary>
        private bool Procurar()
        {
            if (dinamico == null) dinamico = transform.Find("Conteudo dinamico");
            if (areaOlhar == null) areaOlhar = transform.Find(NomeAreaOlhar) as RectTransform;
            bool achou = false;
            for (int i = 0; i < controles.Length; i++)
            {
                if (controles[i] != null) continue;
                Transform t = transform.Find(LayoutControles.Nomes[i]);
                if (t == null && dinamico != null) t = dinamico.Find(LayoutControles.Nomes[i]);
                if (t == null) continue;
                controles[i] = (RectTransform)t;
                faltam--;
                achou = true;
            }
            return achou;
        }

        public void Aplicar()
        {
            // Destruído sem o OnDestroy (objeto que nunca ficou ativo, testes no editor): para de ouvir em vez de quebrar.
            if (this == null)
            {
                Configuracoes.Mudou -= Aplicar;
                return;
            }
            Procurar();
            float tamanho = Configuracoes.TamanhoBotoes;
            float opacidade = Configuracoes.OpacidadeBotoes;
            bool canhoto = Configuracoes.Canhoto;
            if (areaOlhar != null)
            {
                areaOlhar.anchorMin = new Vector2(canhoto ? 0f : 0.4f, 0f);
                areaOlhar.anchorMax = new Vector2(canhoto ? 0.6f : 1f, 1f);
            }
            for (int i = 0; i < controles.Length; i++)
            {
                RectTransform controle = controles[i];
                if (controle == null) continue;
                Vector2 posicao = LayoutControles.Posicao(LayoutControles.Nomes[i], tamanho, out float escala, out bool direita);
                if (canhoto)
                {
                    posicao.x = -posicao.x;
                    direita = !direita;
                }
                controle.anchorMin = controle.anchorMax = new Vector2(direita ? 1f : 0f, 0f);
                controle.anchoredPosition = posicao;
                if (escala > 0f)
                {
                    if (controle.TryGetComponent(out RespostaBotaoUI mola)) mola.DefinirEscalaBase(Vector3.one * escala);
                    else controle.localScale = Vector3.one * escala;
                }
                if (!controle.TryGetComponent(out CanvasGroup grupo))
                {
                    if (opacidade >= 1f) continue; // opacidade total: não precisa do componente
                    grupo = controle.gameObject.AddComponent<CanvasGroup>();
                }
                grupo.alpha = opacidade;
            }
        }
    }
}
