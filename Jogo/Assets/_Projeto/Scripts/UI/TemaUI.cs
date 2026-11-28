using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Jogo.UI
{
    /// <summary>
    /// Tema da interface (P6): a paleta única do Arthur, os sprites 9-slice (Assets/_Projeto/UI/Sprites),
    /// os ícones (Assets/_Projeto/UI/Icones, game-icons.net) e as fontes TextMeshPro Fredoka com contorno
    /// e sombra (Assets/_Projeto/UI/Fontes). O asset fica em Resources/TemaUI.asset e é preenchido pelo
    /// editor (Jogo > Montar tema da interface). Sem nada disso, a HUD não deve quebrar (null = usar padrão).
    /// </summary>
    [CreateAssetMenu(fileName = "TemaUI", menuName = "Jogo/Tema da interface")]
    public class TemaUI : ScriptableObject
    {
        // ---------- Paleta única (decisão do Arthur, 22/11/2026) ----------
        public static readonly Color Painel = Hex("#3B2516", 0.92f);
        public static readonly Color FaceBotao = Hex("#5C3A21");
        public static readonly Color RealceBotao = Hex("#8A5A34");
        public static readonly Color BordaBaixo = Hex("#24160C");
        public static readonly Color Sombra = new Color(0f, 0f, 0f, 0.35f);
        public static readonly Color TextoClaro = Hex("#FFF4DC");
        public static readonly Color Pergaminho = Hex("#F3E3C0");
        public static readonly Color PergaminhoEscuro = Hex("#E2CB98");
        public static readonly Color TextoEscuro = Hex("#3A2414");
        public static readonly Color Latao = Hex("#FFC94A");
        public static readonly Color LataoBorda = Hex("#B87A16");
        public static readonly Color Perigo = Hex("#D2553F");
        public static readonly Color PerigoBorda = Hex("#8E2E20");
        public static readonly Color Indisponivel = Hex("#7A6A58", 0.6f);
        // M3-05: "tem o suficiente" (verde) sobre pergaminho e sobre a madeira escura.
        public static readonly Color Disponivel = Hex("#3F8A2A");
        public static readonly Color DisponivelClaro = Hex("#9BDB72");
        public static readonly Color BarraVida = Hex("#E8504A");
        public static readonly Color BarraFome = Hex("#F39A2E");
        public static readonly Color BarraSede = Hex("#4CC3FF");
        public static readonly Color BarraTrilho = Hex("#1E120A", 0.7f);

        [Header("Sprites 9-slice (UI/Sprites)")]
        public Sprite botaoMadeira;        // face #5C3A21, realce em cima, borda de baixo escura, cantos bem arredondados
        public Sprite botaoLatao;          // ação principal e seleção
        public Sprite botaoPerigo;         // sair, apagar, alerta
        public Sprite painel;              // painel de madeira escura (92%)
        public Sprite pergaminho;          // fundo dos cartões/listas
        public Sprite cartao;              // cartão de item/receita (pergaminho com borda)
        public Sprite cartaoSelecionado;   // cartão com borda de latão
        public Sprite slot;                // espaço da barra de ferramentas
        public Sprite slotSelecionado;     // espaço selecionado (latão)
        public Sprite barraTrilho;         // trilho das barras de status
        public Sprite barraPreenchimento;  // preenchimento branco (tingido por cor)
        public Sprite joystickBase;
        public Sprite joystickPino;
        public Sprite sombra;              // sombra suave 9-slice (colocar atrás de botões/painéis)

        [Header("Ícones (UI/Icones, brancos; tingir com TextoClaro)")]
        public Sprite[] icones;

        [Header("Fontes TextMeshPro (UI/Fontes)")]
        public TMP_FontAsset fonteBold;
        public TMP_FontAsset fonteSemiBold;
        public Material contornoBold;      // preset: contorno #24160C 85% + sombra preta 45%
        public Material contornoSemiBold;

        private static TemaUI atual;
        private Dictionary<string, Sprite> porNome;

        public static TemaUI Atual
        {
            get
            {
                if (atual == null) atual = Resources.Load<TemaUI>("TemaUI");
                return atual;
            }
        }

        /// <summary>Ícone pelo nome do arquivo (ex.: "ic_mochila"); null se não existir.</summary>
        public Sprite Icone(string nome)
        {
            if (porNome == null)
            {
                porNome = new Dictionary<string, Sprite>();
                if (icones != null)
                    foreach (Sprite s in icones)
                        if (s != null) porNome[s.name] = s;
            }
            return porNome.TryGetValue(nome, out Sprite sprite) ? sprite : null;
        }

        private static Color Hex(string hex, float alfa = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color cor);
            cor.a = alfa;
            return cor;
        }
    }
}
