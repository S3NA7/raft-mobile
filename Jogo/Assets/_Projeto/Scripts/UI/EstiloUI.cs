using System;
using System.Collections.Generic;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.UI
{
    /// <summary>
    /// Visual da interface no estilo sobrevivência: cores de madeira e pergaminho,
    /// painéis com borda e ícones desenhados por código (não precisa importar imagens).
    /// </summary>
    public static class EstiloUI
    {
        // ---------- Paleta ----------
        public static readonly Color Creme = new Color(1f, 0.95f, 0.84f);
        public static readonly Color MadeiraEscura = new Color(0.2f, 0.13f, 0.08f, 0.92f);
        public static readonly Color Madeira = new Color(0.5f, 0.33f, 0.19f, 1f);
        public static readonly Color MadeiraBorda = new Color(0.66f, 0.47f, 0.27f, 1f);
        public static readonly Color Pergaminho = new Color(0.95f, 0.88f, 0.7f, 1f);
        public static readonly Color PergaminhoEscuro = new Color(0.86f, 0.77f, 0.58f, 1f);
        public static readonly Color TextoEscuro = new Color(0.25f, 0.15f, 0.08f, 1f);
        public static readonly Color Musgo = new Color(0.34f, 0.56f, 0.24f, 1f);
        public static readonly Color Perigo = new Color(0.72f, 0.18f, 0.14f, 1f);
        public static readonly Color Ouro = new Color(0.99f, 0.78f, 0.3f, 1f);
        public static readonly Color Contorno = new Color(0.1f, 0.06f, 0.03f, 0.9f);
        public static readonly Color CorVida = new Color(0.9f, 0.26f, 0.26f);
        public static readonly Color CorFome = new Color(0.96f, 0.6f, 0.2f);
        public static readonly Color CorSede = new Color(0.32f, 0.72f, 0.98f);

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => cache.Clear();

        // ---------- Painéis e botões ----------

        /// <summary>Retângulo arredondado com borda (estica sem deformar os cantos).</summary>
        public static Sprite Painel(Color fundo, Color borda, int raio = 18, int espessura = 4)
        {
            string chave = $"painel_{fundo}_{borda}_{raio}_{espessura}";
            if (cache.TryGetValue(chave, out Sprite pronto)) return pronto;

            int tamanho = raio * 2 + 8;
            var textura = NovaTextura(tamanho);
            var centro = new Vector2(tamanho / 2f, tamanho / 2f);
            var metade = new Vector2(tamanho / 2f, tamanho / 2f);
            for (int y = 0; y < tamanho; y++)
            {
                for (int x = 0; x < tamanho; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = CaixaArredondada(p, centro, metade, raio);
                    textura.SetPixel(x, y, Pintar(d, fundo, borda, espessura));
                }
            }
            textura.Apply();
            float corte = raio + 2;
            Sprite sprite = Sprite.Create(textura, new Rect(0, 0, tamanho, tamanho), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(corte, corte, corte, corte));
            cache[chave] = sprite;
            return sprite;
        }

        /// <summary>Círculo com anel (botões redondos de toque).</summary>
        public static Sprite Circulo(Color fundo, Color anel, int espessura)
        {
            string chave = $"circulo_{fundo}_{anel}_{espessura}";
            if (cache.TryGetValue(chave, out Sprite pronto)) return pronto;

            const int tamanho = 256;
            var textura = NovaTextura(tamanho);
            float raio = tamanho / 2f - 1f;
            var centro = new Vector2(tamanho / 2f, tamanho / 2f);
            for (int y = 0; y < tamanho; y++)
            {
                for (int x = 0; x < tamanho; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centro) - raio;
                    textura.SetPixel(x, y, Pintar(d, fundo, anel, espessura));
                }
            }
            textura.Apply();
            Sprite sprite = Sprite.Create(textura, new Rect(0, 0, tamanho, tamanho), new Vector2(0.5f, 0.5f), 100f);
            cache[chave] = sprite;
            return sprite;
        }

        private static Color Pintar(float distancia, Color fundo, Color borda, float espessura)
        {
            float alfa = Mathf.Clamp01(0.5f - distancia);
            float dentro = Mathf.Clamp01(-distancia - espessura + 0.5f); // 1 = miolo, 0 = borda
            Color cor = Color.Lerp(borda, fundo, dentro);
            cor.a *= alfa;
            return cor;
        }

        // ---------- Ícones ----------

        /// <summary>Ícones brancos (pinte com Image.color): coracao, comida, gota, gancho, seta, mao, lanca, mochila, martelo, ancora, menu, fechar, alerta.</summary>
        public static Sprite Icone(string nome)
        {
            string chave = "icone_" + nome;
            if (cache.TryGetValue(chave, out Sprite pronto)) return pronto;

            var p = new Pintor(128);
            switch (nome)
            {
                case "coracao":
                    p.Somar(q => Circ(q, V(0.34f, 0.62f), 0.2f));
                    p.Somar(q => Circ(q, V(0.66f, 0.62f), 0.2f));
                    p.Somar(q => Tri(q, V(0.15f, 0.56f), V(0.85f, 0.56f), V(0.5f, 0.12f)));
                    break;
                case "comida":
                    p.Somar(q => Circ(q, V(0.4f, 0.6f), 0.25f));
                    p.Somar(q => Seg(q, V(0.52f, 0.46f), V(0.76f, 0.22f), 0.07f));
                    p.Somar(q => Circ(q, V(0.75f, 0.13f), 0.075f));
                    p.Somar(q => Circ(q, V(0.86f, 0.24f), 0.075f));
                    break;
                case "gota":
                    p.Somar(q => Circ(q, V(0.5f, 0.38f), 0.26f));
                    p.Somar(q => Tri(q, V(0.26f, 0.46f), V(0.74f, 0.46f), V(0.5f, 0.92f)));
                    break;
                case "gancho":
                    p.Somar(q => Anel(q, V(0.5f, 0.86f), 0.07f, 0.05f));
                    p.Somar(q => Seg(q, V(0.5f, 0.79f), V(0.5f, 0.38f), 0.055f));
                    p.Somar(q => Mathf.Max(Anel(q, V(0.36f, 0.38f), 0.14f, 0.1f), q.y - 0.38f));
                    p.Somar(q => Tri(q, V(0.17f, 0.36f), V(0.29f, 0.36f), V(0.2f, 0.52f)));
                    break;
                case "seta":
                    p.Somar(q => Tri(q, V(0.18f, 0.5f), V(0.82f, 0.5f), V(0.5f, 0.86f)));
                    p.Somar(q => Caixa(q, V(0.5f, 0.3f), V(0.1f, 0.2f), 0.03f));
                    break;
                case "mao":
                    p.Somar(q => Caixa(q, V(0.52f, 0.36f), V(0.2f, 0.18f), 0.07f));
                    for (int i = 0; i < 4; i++)
                    {
                        float x = 0.37f + i * 0.1f;
                        float topo = i == 0 || i == 3 ? 0.7f : 0.8f;
                        p.Somar(q => Seg(q, V(x, 0.5f), V(x, topo), 0.045f));
                    }
                    p.Somar(q => Seg(q, V(0.33f, 0.36f), V(0.18f, 0.55f), 0.05f));
                    break;
                case "lanca":
                    p.Somar(q => Seg(q, V(0.16f, 0.16f), V(0.68f, 0.68f), 0.04f));
                    p.Somar(q => Tri(q, V(0.9f, 0.9f), V(0.6f, 0.78f), V(0.78f, 0.6f)));
                    break;
                case "mochila":
                    p.Somar(q => Caixa(q, V(0.5f, 0.42f), V(0.28f, 0.3f), 0.09f));
                    p.Somar(q => Mathf.Max(Anel(q, V(0.5f, 0.72f), 0.13f, 0.06f), 0.72f - q.y));
                    p.Tirar(q => Caixa(q, V(0.5f, 0.52f), V(0.24f, 0.018f), 0f));
                    p.Tirar(q => Caixa(q, V(0.5f, 0.3f), V(0.13f, 0.08f), 0.03f));
                    p.Somar(q => Caixa(q, V(0.5f, 0.3f), V(0.1f, 0.055f), 0.02f));
                    break;
                case "martelo":
                    p.Somar(q => Caixa(q, V(0.5f, 0.74f), V(0.3f, 0.1f), 0.03f));
                    p.Somar(q => Caixa(q, V(0.5f, 0.38f), V(0.065f, 0.3f), 0.03f));
                    break;
                case "ancora":
                    p.Somar(q => Anel(q, V(0.5f, 0.84f), 0.07f, 0.045f));
                    p.Somar(q => Seg(q, V(0.5f, 0.77f), V(0.5f, 0.16f), 0.045f));
                    p.Somar(q => Seg(q, V(0.34f, 0.64f), V(0.66f, 0.64f), 0.04f));
                    p.Somar(q => Mathf.Max(Anel(q, V(0.5f, 0.44f), 0.28f, 0.07f), q.y - 0.44f));
                    p.Somar(q => Tri(q, V(0.14f, 0.44f), V(0.3f, 0.44f), V(0.22f, 0.58f)));
                    p.Somar(q => Tri(q, V(0.7f, 0.44f), V(0.86f, 0.44f), V(0.78f, 0.58f)));
                    break;
                case "menu":
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.3f + i * 0.2f;
                        p.Somar(q => Seg(q, V(0.22f, y), V(0.78f, y), 0.055f));
                    }
                    break;
                case "fechar":
                    p.Somar(q => Seg(q, V(0.25f, 0.25f), V(0.75f, 0.75f), 0.07f));
                    p.Somar(q => Seg(q, V(0.25f, 0.75f), V(0.75f, 0.25f), 0.07f));
                    break;
                case "alerta":
                    p.Somar(q => Tri(q, V(0.08f, 0.14f), V(0.92f, 0.14f), V(0.5f, 0.9f)));
                    p.Tirar(q => Seg(q, V(0.5f, 0.62f), V(0.5f, 0.42f), 0.05f));
                    p.Tirar(q => Circ(q, V(0.5f, 0.28f), 0.05f));
                    break;
                case "vara":
                    p.Somar(q => Seg(q, V(0.14f, 0.14f), V(0.8f, 0.86f), 0.035f));
                    p.Somar(q => Circ(q, V(0.28f, 0.3f), 0.08f));
                    p.Somar(q => Seg(q, V(0.8f, 0.86f), V(0.84f, 0.42f), 0.012f));
                    p.Somar(q => Circ(q, V(0.84f, 0.36f), 0.06f));
                    break;
                case "peixe":
                    p.Somar(q => Elipse(q, V(0.44f, 0.5f), V(0.3f, 0.17f)));
                    p.Somar(q => Tri(q, V(0.68f, 0.5f), V(0.92f, 0.72f), V(0.92f, 0.28f)));
                    p.Tirar(q => Circ(q, V(0.27f, 0.54f), 0.035f));
                    break;
                case "carne":
                    p.Somar(q => Elipse(q, V(0.42f, 0.56f), V(0.3f, 0.24f)));
                    p.Somar(q => Seg(q, V(0.62f, 0.4f), V(0.8f, 0.2f), 0.05f));
                    p.Somar(q => Circ(q, V(0.78f, 0.12f), 0.055f));
                    p.Somar(q => Circ(q, V(0.88f, 0.22f), 0.055f));
                    break;
                case "coco":
                    p.Somar(q => Circ(q, V(0.5f, 0.48f), 0.32f));
                    p.Tirar(q => Circ(q, V(0.4f, 0.62f), 0.045f));
                    p.Tirar(q => Circ(q, V(0.6f, 0.62f), 0.045f));
                    p.Tirar(q => Circ(q, V(0.5f, 0.47f), 0.045f));
                    break;
                case "fundacao":
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.3f + i * 0.2f;
                        p.Somar(q => Caixa(q, V(0.5f, y), V(0.36f, 0.08f), 0.02f));
                    }
                    break;
                case "parede":
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 0.3f + i * 0.2f;
                        p.Somar(q => Caixa(q, V(x, 0.5f), V(0.08f, 0.34f), 0.02f));
                    }
                    p.Somar(q => Caixa(q, V(0.5f, 0.66f), V(0.36f, 0.035f), 0.01f));
                    break;
                case "purificador":
                    p.Somar(q => Caixa(q, V(0.5f, 0.27f), V(0.3f, 0.14f), 0.03f));
                    p.Somar(q => Circ(q, V(0.5f, 0.6f), 0.13f));
                    p.Somar(q => Tri(q, V(0.37f, 0.64f), V(0.63f, 0.64f), V(0.5f, 0.9f)));
                    break;
                case "grelha":
                    p.Somar(q => Circ(q, V(0.5f, 0.42f), 0.2f));
                    p.Somar(q => Tri(q, V(0.3f, 0.46f), V(0.7f, 0.46f), V(0.5f, 0.9f)));
                    p.Tirar(q => Circ(q, V(0.5f, 0.38f), 0.08f));
                    p.Somar(q => Seg(q, V(0.18f, 0.14f), V(0.82f, 0.14f), 0.04f));
                    break;
                case "rede":
                    p.Somar(q => Mathf.Abs(Caixa(q, V(0.5f, 0.5f), V(0.34f, 0.34f), 0.04f)) - 0.035f);
                    for (int i = 0; i < 3; i++)
                    {
                        float c = 0.33f + i * 0.17f;
                        p.Somar(q => Seg(q, V(c, 0.18f), V(c, 0.82f), 0.02f));
                        p.Somar(q => Seg(q, V(0.18f, c), V(0.82f, c), 0.02f));
                    }
                    break;
                case "horta":
                    p.Somar(q => Caixa(q, V(0.5f, 0.22f), V(0.36f, 0.1f), 0.03f));
                    p.Somar(q => Seg(q, V(0.5f, 0.3f), V(0.5f, 0.62f), 0.03f));
                    p.Somar(q => Elipse(q, V(0.36f, 0.62f), V(0.15f, 0.08f)));
                    p.Somar(q => Elipse(q, V(0.64f, 0.7f), V(0.15f, 0.08f)));
                    break;
                case "vela":
                    p.Somar(q => Seg(q, V(0.42f, 0.12f), V(0.42f, 0.9f), 0.03f));
                    p.Somar(q => Tri(q, V(0.47f, 0.86f), V(0.47f, 0.24f), V(0.86f, 0.28f)));
                    p.Somar(q => Seg(q, V(0.14f, 0.12f), V(0.86f, 0.12f), 0.045f));
                    break;
                case "cama":
                    p.Somar(q => Caixa(q, V(0.5f, 0.34f), V(0.38f, 0.09f), 0.03f));
                    p.Somar(q => Caixa(q, V(0.56f, 0.48f), V(0.3f, 0.06f), 0.03f));
                    p.Somar(q => Elipse(q, V(0.22f, 0.5f), V(0.1f, 0.07f)));
                    p.Somar(q => Seg(q, V(0.15f, 0.26f), V(0.15f, 0.12f), 0.035f));
                    p.Somar(q => Seg(q, V(0.85f, 0.26f), V(0.85f, 0.12f), 0.035f));
                    break;
                default:
                    p.Somar(q => Circ(q, V(0.5f, 0.5f), 0.3f));
                    break;
            }

            Sprite sprite = p.Gerar();
            cache[chave] = sprite;
            return sprite;
        }

        /// <summary>Ícone de um item: as estações usam o desenho próprio (rede, vela...), os outros o do formato.</summary>
        public static Sprite IconeDoItem(ItemDefinicao item)
        {
            if (item == null) return Icone("");
            if (item.forma == FormaItem.Estacao) return Icone(item.id);
            return IconeItem(item.forma);
        }

        /// <summary>Ícone branco do formato de um item (pinte com a cor do item).</summary>
        public static Sprite IconeItem(FormaItem forma)
        {
            string chave = "item_" + forma;
            if (cache.TryGetValue(chave, out Sprite pronto)) return pronto;

            var p = new Pintor(128);
            switch (forma)
            {
                case FormaItem.Tabua:
                    p.Somar(q => Seg(q, V(0.16f, 0.32f), V(0.84f, 0.68f), 0.11f));
                    p.Tirar(q => Seg(q, V(0.3f, 0.42f), V(0.7f, 0.63f), 0.012f));
                    break;
                case FormaItem.Folha:
                    p.Somar(q => Mathf.Max(Circ(q, V(0.32f, 0.68f), 0.42f), Circ(q, V(0.68f, 0.32f), 0.42f)));
                    p.Tirar(q => Seg(q, V(0.25f, 0.25f), V(0.72f, 0.72f), 0.018f));
                    p.Somar(q => Seg(q, V(0.12f, 0.12f), V(0.28f, 0.28f), 0.03f));
                    break;
                case FormaItem.Plastico:
                    p.Somar(q => Caixa(q, V(0.5f, 0.38f), V(0.18f, 0.26f), 0.08f));
                    p.Somar(q => Caixa(q, V(0.5f, 0.74f), V(0.07f, 0.1f), 0.02f));
                    p.Somar(q => Caixa(q, V(0.5f, 0.85f), V(0.09f, 0.03f), 0.01f));
                    break;
                case FormaItem.Barril:
                    p.Somar(q => Caixa(q, V(0.5f, 0.5f), V(0.27f, 0.36f), 0.12f));
                    p.Tirar(q => Caixa(q, V(0.5f, 0.32f), V(0.3f, 0.02f), 0f));
                    p.Tirar(q => Caixa(q, V(0.5f, 0.68f), V(0.3f, 0.02f), 0f));
                    break;
                case FormaItem.Batata:
                    p.Somar(q => Elipse(q, V(0.5f, 0.5f), V(0.34f, 0.24f)));
                    break;
                case FormaItem.Corda:
                    p.Somar(q => Anel(q, V(0.5f, 0.5f), 0.28f, 0.1f));
                    p.Somar(q => Anel(q, V(0.5f, 0.5f), 0.12f, 0.08f));
                    break;
                case FormaItem.Copo:
                    p.Somar(q => Tri(q, V(0.24f, 0.8f), V(0.76f, 0.8f), V(0.5f, 0.05f)));
                    p.Somar(q => Caixa(q, V(0.5f, 0.45f), V(0.2f, 0.33f), 0.05f));
                    p.Tirar(q => Caixa(q, V(0.5f, 0.12f), V(0.3f, 0.06f), 0f));
                    break;
                case FormaItem.Lanca:
                    return Icone("lanca");
                case FormaItem.Vara:
                    return Icone("vara");
                case FormaItem.Peixe:
                    return Icone("peixe");
                case FormaItem.Carne:
                    return Icone("carne");
                case FormaItem.Coco:
                    return Icone("coco");
                case FormaItem.Pedra:
                    p.Somar(q => Elipse(q, V(0.5f, 0.44f), V(0.34f, 0.24f)));
                    p.Somar(q => Elipse(q, V(0.42f, 0.56f), V(0.2f, 0.16f)));
                    break;
                case FormaItem.PecaMotor:
                    p.Somar(q => Circ(q, V(0.5f, 0.5f), 0.25f));
                    for (int i = 0; i < 8; i++)
                    {
                        float angulo = i * Mathf.PI / 4f;
                        Vector2 dente = V(0.5f + Mathf.Cos(angulo) * 0.3f, 0.5f + Mathf.Sin(angulo) * 0.3f);
                        p.Somar(q => Circ(q, dente, 0.07f));
                    }
                    p.Tirar(q => Circ(q, V(0.5f, 0.5f), 0.09f));
                    break;
                default:
                    p.Somar(q => Caixa(q, V(0.5f, 0.42f), V(0.3f, 0.24f), 0.05f));
                    p.Somar(q => Caixa(q, V(0.5f, 0.74f), V(0.18f, 0.08f), 0.03f));
                    break;
            }

            Sprite sprite = p.Gerar();
            cache[chave] = sprite;
            return sprite;
        }

        // ---------- Desenho por distância (SDF) ----------

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static float Circ(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        private static float Anel(Vector2 p, Vector2 c, float r, float espessura) => Mathf.Abs((p - c).magnitude - r) - espessura * 0.5f;

        private static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        private static float Caixa(Vector2 p, Vector2 c, Vector2 metade, float r)
        {
            Vector2 d = p - c;
            Vector2 q = new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)) - metade + new Vector2(r, r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        private static float CaixaArredondada(Vector2 p, Vector2 c, Vector2 metade, float r) => Caixa(p, c, metade, r);

        private static float Elipse(Vector2 p, Vector2 c, Vector2 raios)
        {
            Vector2 d = p - c;
            float k = new Vector2(d.x / raios.x, d.y / raios.y).magnitude;
            return (k - 1f) * Mathf.Min(raios.x, raios.y);
        }

        private static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static Texture2D NovaTextura(int tamanho)
        {
            return new Texture2D(tamanho, tamanho, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }

        /// <summary>Junta formas (somar) e recorta formas (tirar) numa imagem branca com bordas suaves.</summary>
        private class Pintor
        {
            private readonly int tamanho;
            private readonly float[] alfa;

            public Pintor(int tamanho)
            {
                this.tamanho = tamanho;
                alfa = new float[tamanho * tamanho];
            }

            public void Somar(Func<Vector2, float> forma) => Aplicar(forma, true);
            public void Tirar(Func<Vector2, float> forma) => Aplicar(forma, false);

            private void Aplicar(Func<Vector2, float> forma, bool somar)
            {
                for (int y = 0; y < tamanho; y++)
                {
                    for (int x = 0; x < tamanho; x++)
                    {
                        var p = new Vector2((x + 0.5f) / tamanho, (y + 0.5f) / tamanho);
                        float cobertura = Mathf.Clamp01(0.5f - forma(p) * tamanho);
                        int i = y * tamanho + x;
                        alfa[i] = somar ? Mathf.Max(alfa[i], cobertura) : Mathf.Min(alfa[i], 1f - cobertura);
                    }
                }
            }

            public Sprite Gerar()
            {
                Texture2D textura = NovaTextura(tamanho);
                var cores = new Color[alfa.Length];
                for (int i = 0; i < alfa.Length; i++) cores[i] = new Color(1f, 1f, 1f, alfa[i]);
                textura.SetPixels(cores);
                textura.Apply();
                return Sprite.Create(textura, new Rect(0, 0, tamanho, tamanho), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }

    /// <summary>Mantém a interface dentro da área segura da tela (longe do entalhe da câmera e das bordas curvas).</summary>
    public class AreaSegura : MonoBehaviour
    {
        private Rect ultimaArea;
        private Vector2Int ultimaTela;

        private void Update()
        {
            Rect area = Screen.safeArea;
            var tela = new Vector2Int(Screen.width, Screen.height);
            if (area == ultimaArea && tela == ultimaTela) return;
            ultimaArea = area;
            ultimaTela = tela;
            if (tela.x <= 0 || tela.y <= 0) return;

            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(area.xMin / tela.x, area.yMin / tela.y);
            rect.anchorMax = new Vector2(area.xMax / tela.x, area.yMax / tela.y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
