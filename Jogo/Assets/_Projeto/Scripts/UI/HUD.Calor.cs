using Jogo.Mundo;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Termômetro (E4 / M3-01): placa compacta no estilo TemaUI logo abaixo da insígnia de nível,
    /// com 4 estados visuais claros (0 a 3: cor da placa, cor do ícone e 3 segmentos progressivos).
    /// Pulsa somente no nível 3 quando há dano real (com roupa térmica fica em latão, sem pulsar).
    /// Zero alocação por quadro; tudo no AtlasUI.
    /// </summary>
    public partial class HUD
    {
        private const int SegmentosCalor = 3;

        private Image placaCalor;
        private Image iconeCalor;
        private readonly Image[] segmentosCalor = new Image[SegmentosCalor];
        private int nivelCalorMostrado = -1;
        private bool danoCalorMostrado;
        private bool calorPulsando;

        private void CriarCalor()
        {
            // Alinhada abaixo da insígnia de nível (X 382..470, Y -103..-163), nivelada com a base do status.
            placaCalor = Placa("Calor fundo", dinamico, CimaEsquerda, new Vector2(426f, -133f), new Vector2(88f, 60f), Superficie.Painel);
            placaCalor.color = new Color(1f, 1f, 1f, 0.82f);

            iconeCalor = Imagem("Termometro", placaCalor.transform, Meio, new Vector2(0f, 8f), Vector2.one * 30f,
                IconeTemaOuReserva("ic_calor", "alerta"), TemaUI.TextoClaro);
            iconeCalor.preserveAspect = true;

            // 3 segmentos progressivos embaixo do ícone (escala visual imediata para os níveis 0, 1, 2 e 3).
            for (int i = 0; i < SegmentosCalor; i++)
            {
                float x = (i - 1) * 23f;
                Image trilho = Placa("Calor trilho " + i, placaCalor.transform, Meio, new Vector2(x, -18f),
                    new Vector2(20f, 8f), Superficie.Trilho);
                Image barra = Placa("Calor seg " + i, trilho.transform, Meio, Vector2.zero,
                    new Vector2(16f, 4f), Superficie.Preenchimento);
                barra.enabled = false;
                segmentosCalor[i] = barra;
            }

            dinamico.SetAsLastSibling();
        }

        private void AtualizarCalor()
        {
            VerificarReceitasAprendidas(); // E5: blueprint aprendido aparece na mochila
            if (placaCalor == null || iconeCalor == null) return;

            int nivel = Mathf.Clamp(SistemaCalor.NivelAtual, 0, 3);
            bool tomandoDano = nivel >= 3 && SistemaCalor.TomandoDano;

            if (nivel != nivelCalorMostrado || tomandoDano != danoCalorMostrado)
            {
                nivelCalorMostrado = nivel;
                danoCalorMostrado = tomandoDano;
                AplicarEstadoCalor(nivel, tomandoDano);
            }

            if (tomandoDano)
            {
                float onda = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
                float pulso = 1f + 0.14f * onda;
                iconeCalor.rectTransform.localScale = new Vector3(pulso, pulso, 1f);
                placaCalor.color = Transparencia(Color.white, 0.86f + 0.14f * onda);
                calorPulsando = true;
            }
            else if (calorPulsando)
            {
                iconeCalor.rectTransform.localScale = Vector3.one;
                calorPulsando = false;
            }
        }

        private void AplicarEstadoCalor(int nivel, bool tomandoDano)
        {
            Superficie superficie;
            Color corPlaca;
            Color corIcone;
            Color corSegmento;

            if (tomandoDano)
            {
                // Nível 3 com dano real: placa vermelha de perigo + ícone claro + 3 segmentos em latão.
                superficie = Superficie.Perigo;
                corPlaca = Color.white;
                corIcone = TemaUI.TextoClaro;
                corSegmento = TemaUI.Latao;
            }
            else if (nivel >= 3)
            {
                // Nível 3 protegido (roupa térmica): moldura de latão + 3 segmentos cheios, sem pulsar.
                superficie = Superficie.SlotSelecionado;
                corPlaca = Color.white;
                corIcone = TemaUI.Latao;
                corSegmento = TemaUI.Latao;
            }
            else if (nivel == 2)
            {
                // Nível 2 (quente): borda de latão + 2 segmentos âmbar.
                superficie = Superficie.SlotSelecionado;
                corPlaca = Color.white;
                corIcone = TemaUI.BarraFome;
                corSegmento = TemaUI.BarraFome;
            }
            else if (nivel == 1)
            {
                // Nível 1 (morno): placa de madeira mais firme + 1 segmento claro.
                superficie = Superficie.Painel;
                corPlaca = new Color(1f, 1f, 1f, 0.90f);
                corIcone = TemaUI.TextoClaro;
                corSegmento = TemaUI.TextoClaro;
            }
            else
            {
                // Nível 0 (ameno): discreto, alinhado ao status, 0 segmentos acesos.
                superficie = Superficie.Painel;
                corPlaca = new Color(1f, 1f, 1f, 0.82f);
                corIcone = Color.Lerp(TemaUI.BarraSede, TemaUI.TextoClaro, 0.4f);
                corSegmento = TemaUI.BarraSede;
            }

            EstiloUI.Aplicar(placaCalor, superficie);
            placaCalor.color = corPlaca;
            iconeCalor.color = corIcone;
            iconeCalor.rectTransform.localScale = Vector3.one;

            for (int i = 0; i < SegmentosCalor; i++)
            {
                Image seg = segmentosCalor[i];
                if (seg == null) continue;
                bool aceso = i < nivel;
                if (seg.enabled != aceso) seg.enabled = aceso;
                if (aceso) seg.color = corSegmento;
            }
        }
    }
}
