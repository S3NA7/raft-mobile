using System.Collections.Generic;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jogo.UI
{
    /// <summary>Recursos compartilhados. Arte de reserva somente quando faltar um recurso do tema.</summary>
    public static class EstiloUI
    {
        public enum Superficie { Madeira, Latao, Perigo, Painel, Pergaminho, Cartao, CartaoSelecionado,
            Slot, SlotSelecionado, Trilho, Preenchimento, JoystickBase, JoystickPino, Sombra }

        private static TemaUI tema;
        private static bool consultouTema;
        private static TMP_FontAsset fonteReserva;
        private static readonly Dictionary<string, Sprite> icones = new Dictionary<string, Sprite>();
        private static readonly Dictionary<Superficie, Sprite> superficies = new Dictionary<Superficie, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            tema = null;
            consultouTema = false;
            icones.Clear();
            superficies.Clear();
        }

        public static TemaUI Tema
        {
            get
            {
                // Não repetir Resources.Load por quadro nas cenas de teste sem tema.
                if (!consultouTema) { tema = TemaUI.Atual; consultouTema = true; }
                return tema;
            }
        }

        public static Sprite Sprite(Superficie tipo)
        {
            if (superficies.TryGetValue(tipo, out Sprite pronto)) return pronto;
            TemaUI t = Tema;
            Sprite resultado = null;
            if (t != null)
            {
                switch (tipo)
                {
                    case Superficie.Madeira: resultado = t.botaoMadeira; break;
                    case Superficie.Latao: resultado = t.botaoLatao; break;
                    case Superficie.Perigo: resultado = t.botaoPerigo; break;
                    case Superficie.Painel: resultado = t.painel; break;
                    case Superficie.Pergaminho: resultado = t.pergaminho; break;
                    case Superficie.Cartao: resultado = t.cartao; break;
                    case Superficie.CartaoSelecionado: resultado = t.cartaoSelecionado; break;
                    case Superficie.Slot: resultado = t.slot; break;
                    case Superficie.SlotSelecionado: resultado = t.slotSelecionado; break;
                    case Superficie.Trilho: resultado = t.barraTrilho; break;
                    case Superficie.Preenchimento: resultado = t.barraPreenchimento; break;
                    case Superficie.JoystickBase: resultado = t.joystickBase; break;
                    case Superficie.JoystickPino: resultado = t.joystickPino; break;
                    case Superficie.Sombra: resultado = t.sombra; break;
                }
            }
            if (resultado == null)
            {
                Color cor = TemaUI.FaceBotao;
                switch (tipo)
                {
                    case Superficie.Latao: cor = TemaUI.Latao; break;
                    case Superficie.Perigo: cor = TemaUI.Perigo; break;
                    case Superficie.Painel: cor = TemaUI.Painel; break;
                    case Superficie.Pergaminho: cor = TemaUI.Pergaminho; break;
                    case Superficie.Cartao:
                    case Superficie.CartaoSelecionado: cor = TemaUI.PergaminhoEscuro; break;
                    case Superficie.Trilho: cor = TemaUI.BarraTrilho; break;
                    case Superficie.Preenchimento: cor = Color.white; break;
                    case Superficie.Sombra: cor = TemaUI.Sombra; break;
                }
                Color borda = tipo == Superficie.CartaoSelecionado || tipo == Superficie.SlotSelecionado
                    ? TemaUI.Latao : TemaUI.BordaBaixo;
                resultado = ArteReservaUI.Painel(cor, tipo == Superficie.Preenchimento || tipo == Superficie.Sombra ? cor : borda, 18, 3);
            }
            superficies[tipo] = resultado;
            return resultado;
        }

        public static void Aplicar(Image imagem, Superficie tipo)
        {
            imagem.sprite = Sprite(tipo);
            imagem.type = Image.Type.Sliced;
            imagem.color = Color.white; // branco neutro: a arte já contém as cores da paleta
        }

        public static Sprite Icone(string nome)
        {
            if (icones.TryGetValue(nome, out Sprite pronto)) return pronto;
            string chave;
            switch (nome)
            {
                case "coracao": chave = "ic_vida"; break;
                case "comida": chave = "ic_fome"; break;
                case "gota": chave = "ic_sede"; break;
                case "martelo": chave = "ic_construir"; break;
                case "menu": chave = "ic_pausa"; break;
                case "seta": chave = "ic_pular"; break;
                case "mao": chave = "ic_usar"; break;
                case "vara": chave = "ic_pescar"; break;
                case "alerta": chave = "ic_tubarao"; break;
                case "alforje": chave = "ic_mochila"; break;
                default: chave = "ic_" + nome; break;
            }
            Sprite resultado = Tema != null ? Tema.Icone(chave) : null;
            if (resultado == null)
            {
                ItemDefinicao item = BancoItens.Item(nome);
                resultado = item != null ? ArteReservaUI.IconeDoItem(item) : ArteReservaUI.Icone(nome);
            }
            icones[nome] = resultado;
            return resultado;
        }

        public static void Tipografia(TextMeshProUGUI texto, bool negrito, bool contorno = true)
        {
            TemaUI t = Tema;
            TMP_FontAsset fonte = t != null ? (negrito ? t.fonteBold : t.fonteSemiBold) : null;
            Material material = t != null && contorno ? (negrito ? t.contornoBold : t.contornoSemiBold) : null;
            if (fonte == null)
            {
                material = null;
                if (fonteReserva == null)
                {
                    fonteReserva = TMP_Settings.defaultFontAsset;
                    if (fonteReserva == null)
                        fonteReserva = TMP_FontAsset.CreateFontAsset(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                }
                fonte = fonteReserva;
            }
            texto.font = fonte;
            texto.fontSharedMaterial = material != null ? material : fonte.material;
        }

        public static ColorBlock CoresBotao()
        {
            ColorBlock cores = ColorBlock.defaultColorBlock;
            cores.normalColor = Color.white;
            cores.highlightedColor = Color.white;
            cores.pressedColor = TemaUI.Pergaminho;
            cores.selectedColor = Color.white;
            cores.disabledColor = TemaUI.Indisponivel;
            cores.fadeDuration = 0.08f;
            return cores;
        }
    }
}
