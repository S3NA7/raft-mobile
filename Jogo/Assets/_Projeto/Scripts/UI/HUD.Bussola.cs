using System.Collections.Generic;
using Jogo.Core;
using Jogo.Mundo;
using Jogo.Progressao;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Faixa fina da bússola no topo central (E2, GDD seções 6 e 15):
    /// - só aparece quando há pelo menos um alvo ativo (hoje: a ilha não visitada + alvos em RegistroBussola);
    /// - mostra de 1 a 3 ícones pequenos com distância aproximada;
    /// - some quando não há alvo (ou enquanto o alerta do tubarão ocupa o topo central).
    /// Zero alocação e zero Find no Update.
    /// </summary>
    public partial class HUD
    {
        private const int MaximoMarcadoresBussola = 3;
        private const int CapacidadeAlvosBussola = 8;
        private const float MeiaLarguraUtilBussola = 178f;
        private const float SeparacaoMinimaMarcadores = 88f;

        private struct AlvoBussolaColetado
        {
            public TipoAlvoBussola tipo;
            public Vector3 posicao;
            public int prioridade;
            public float distancia2;
        }

        private sealed class MarcadorBussolaUI
        {
            public GameObject objeto;
            public RectTransform rect;
            public CanvasGroup grupo;
            public Image icone;
            public TextMeshProUGUI textoDistancia;
            public TipoAlvoBussola ultimoTipo;
            public bool tipoDefinido;
            public int ultimaDistancia = -1;
            public float ultimoX = float.NaN;
            public float ultimoAlfa = -1f;
        }

        private Image faixaBussola;
        private readonly MarcadorBussolaUI[] marcadoresBussola = new MarcadorBussolaUI[MaximoMarcadoresBussola];
        private readonly AlvoBussolaColetado[] alvosBussola = new AlvoBussolaColetado[CapacidadeAlvosBussola];
        private readonly float[] posicoesXBussola = new float[MaximoMarcadoresBussola];
        private readonly float[] alfasBussola = new float[MaximoMarcadoresBussola];
        private readonly int[] ordemXBussola = new int[MaximoMarcadoresBussola];
        private Ilha ilhaBussola;
        private bool buscouIlhaBussola;

        private void CriarBussola()
        {
            faixaBussola = Placa("Bussola", dinamico, CimaMeio, new Vector2(0f, FaixaBussolaY), new Vector2(460f, 48f), Superficie.Painel);
            faixaBussola.color = new Color(1f, 1f, 1f, 0.88f);

            // Canal rebaixado em madeira escura + filete de latão no topo (estética P6, 100% AtlasUI).
            Image trilho = Placa("Canal bussola", faixaBussola.transform, Meio, Vector2.zero, new Vector2(436f, 32f), Superficie.Trilho);
            trilho.color = new Color(1f, 1f, 1f, 0.65f);

            Image friso = Placa("Friso bussola", faixaBussola.transform, Meio, new Vector2(0f, 20f), new Vector2(424f, 3f), Superficie.Preenchimento);
            friso.color = Transparencia(TemaUI.Latao, 0.72f);

            // Tracinhos sutis de escala nas laterais e ponteiro de rumo em latão no centro.
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                Image marca = Placa("Escala bussola " + i, faixaBussola.transform, Meio, new Vector2(i * 75f, 13f),
                    new Vector2(2f, 6f), Superficie.Preenchimento);
                marca.color = Transparencia(TemaUI.TextoClaro, 0.28f);
            }

            Image centroTopo = Placa("Centro bussola", faixaBussola.transform, Meio, new Vector2(0f, 15f), new Vector2(6f, 10f), Superficie.Preenchimento);
            centroTopo.color = TemaUI.Latao;

            Image centroBase = Placa("Centro bussola base", faixaBussola.transform, Meio, new Vector2(0f, -15f), new Vector2(4f, 6f), Superficie.Preenchimento);
            centroBase.color = Transparencia(TemaUI.Latao, 0.6f);

            for (int i = 0; i < MaximoMarcadoresBussola; i++)
            {
                RectTransform item = Novo("Marcador " + i, faixaBussola.transform, Meio, Vector2.zero, new Vector2(92f, 36f));
                var grupo = item.gameObject.AddComponent<CanvasGroup>();
                grupo.interactable = false;
                grupo.blocksRaycasts = false;

                Image icone = Imagem("Icone", item, Meio, new Vector2(-21f, 0f), Vector2.one * 26f,
                    IconeAlvoBussola(TipoAlvoBussola.Ilha), TemaUI.Latao);
                icone.preserveAspect = true;

                TextMeshProUGUI distancia = Texto("Distancia", item, Meio, new Vector2(20f, 0f), new Vector2(58f, 28f),
                    "", 18f, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineLeft, true);

                item.gameObject.SetActive(false);
                marcadoresBussola[i] = new MarcadorBussolaUI
                {
                    objeto = item.gameObject,
                    rect = item,
                    grupo = grupo,
                    icone = icone,
                    textoDistancia = distancia,
                };
            }

            faixaBussola.gameObject.SetActive(false);
            dinamico.SetAsLastSibling();
        }

        private void IniciarBussola()
        {
            if (buscouIlhaBussola) return;
            buscouIlhaBussola = true;
            ilhaBussola = FindAnyObjectByType<Ilha>();
        }

        private void AtualizarBussola()
        {
            if (faixaBussola == null) return;

            // Se o alerta vermelho do tubarão está ocupando o topo central, esconde a bússola por enquanto.
            if (faixaAlerta != null && faixaAlerta.gameObject.activeSelf)
            {
                if (faixaBussola.gameObject.activeSelf) faixaBussola.gameObject.SetActive(false);
                return;
            }

            Partida partida = Partida.Instancia;
            Transform referencia = JogadorLocal != null ? (JogadorLocal.Cabeca != null ? JogadorLocal.Cabeca : JogadorLocal.Transform) : null;
            if (partida == null || partida.Estado == null || referencia == null)
            {
                if (faixaBussola.gameObject.activeSelf) faixaBussola.gameObject.SetActive(false);
                return;
            }

            Vector3 origem = referencia.position;
            int quantidade = ColetarAlvosBussola(partida.Estado, origem);
            if (quantidade == 0)
            {
                if (faixaBussola.gameObject.activeSelf) faixaBussola.gameObject.SetActive(false);
                return;
            }

            if (!faixaBussola.gameObject.activeSelf) faixaBussola.gameObject.SetActive(true);

            int visiveis = quantidade < MaximoMarcadoresBussola ? quantidade : MaximoMarcadoresBussola;

            Vector3 frente = referencia.forward;
            frente.y = 0f;
            if (frente.sqrMagnitude < 1e-4f) frente = Vector3.forward;

            // Calcula posição horizontal e opacidade de cada marcador visível.
            for (int i = 0; i < visiveis; i++)
            {
                Vector3 direcao = alvosBussola[i].posicao - origem;
                direcao.y = 0f;
                float angulo = direcao.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(frente, direcao, Vector3.up) : 0f;
                float normalizado = Mathf.Clamp(angulo / 90f, -1f, 1f);
                posicoesXBussola[i] = normalizado * MeiaLarguraUtilBussola;
                alfasBussola[i] = Mathf.Abs(angulo) > 95f ? 0.58f : 1f;
                ordemXBussola[i] = i;
            }

            // Afasta marcadores muito próximos para não sobrepor os textos de distância.
            if (visiveis > 1)
            {
                for (int i = 1; i < visiveis; i++)
                {
                    int chave = ordemXBussola[i];
                    float xChave = posicoesXBussola[chave];
                    int j = i - 1;
                    while (j >= 0 && posicoesXBussola[ordemXBussola[j]] > xChave)
                    {
                        ordemXBussola[j + 1] = ordemXBussola[j];
                        j--;
                    }
                    ordemXBussola[j + 1] = chave;
                }

                for (int i = 1; i < visiveis; i++)
                {
                    int anterior = ordemXBussola[i - 1];
                    int atual = ordemXBussola[i];
                    float diferenca = posicoesXBussola[atual] - posicoesXBussola[anterior];
                    if (diferenca < SeparacaoMinimaMarcadores)
                    {
                        float ajuste = (SeparacaoMinimaMarcadores - diferenca) * 0.5f;
                        posicoesXBussola[anterior] = Mathf.Clamp(posicoesXBussola[anterior] - ajuste, -MeiaLarguraUtilBussola, MeiaLarguraUtilBussola);
                        posicoesXBussola[atual] = Mathf.Clamp(posicoesXBussola[atual] + ajuste, -MeiaLarguraUtilBussola, MeiaLarguraUtilBussola);
                    }
                }
            }

            for (int i = 0; i < MaximoMarcadoresBussola; i++)
            {
                MarcadorBussolaUI marcador = marcadoresBussola[i];
                if (i >= visiveis)
                {
                    if (marcador.objeto.activeSelf) marcador.objeto.SetActive(false);
                    continue;
                }

                if (!marcador.objeto.activeSelf) marcador.objeto.SetActive(true);

                AlvoBussolaColetado alvo = alvosBussola[i];
                if (!marcador.tipoDefinido || marcador.ultimoTipo != alvo.tipo)
                {
                    marcador.tipoDefinido = true;
                    marcador.ultimoTipo = alvo.tipo;
                    marcador.icone.sprite = IconeAlvoBussola(alvo.tipo);
                    marcador.icone.color = CorAlvoBussola(alvo.tipo);
                }

                int metros = ArredondarDistanciaBussola(Mathf.Sqrt(alvo.distancia2));
                if (marcador.ultimaDistancia != metros)
                {
                    marcador.ultimaDistancia = metros;
                    marcador.textoDistancia.SetText("{0}m", metros);
                }

                float x = posicoesXBussola[i];
                if (float.IsNaN(marcador.ultimoX) || Mathf.Abs(marcador.ultimoX - x) > 0.25f)
                {
                    marcador.ultimoX = x;
                    marcador.rect.anchoredPosition = new Vector2(x, 0f);
                }

                float alfa = alfasBussola[i];
                if (Mathf.Abs(marcador.ultimoAlfa - alfa) > 0.02f)
                {
                    marcador.ultimoAlfa = alfa;
                    marcador.grupo.alpha = alfa;
                }
            }
        }

        private int ColetarAlvosBussola(EstadoJogo estado, Vector3 origem)
        {
            int count = 0;

            // Alvo de hoje: a ilha da cena, enquanto ainda não foi visitada.
            if (!estado.chegouNaIlha && ilhaBussola != null && ilhaBussola.gameObject.activeInHierarchy)
            {
                Vector3 pos = ilhaBussola.transform.position;
                alvosBussola[count++] = new AlvoBussolaColetado
                {
                    tipo = TipoAlvoBussola.Ilha,
                    posicao = pos,
                    prioridade = 10,
                    distancia2 = DistanciaHorizontalQuadrada(origem, pos),
                };
            }

            // Alvos futuros (ilhas temáticas, navios, aviões, drops) via RegistroBussola.
            IReadOnlyList<IAlvoBussola> registrados = RegistroBussola.Alvos;
            for (int i = 0; i < registrados.Count && count < CapacidadeAlvosBussola; i++)
            {
                IAlvoBussola alvo = registrados[i];
                if (alvo == null || !alvo.Ativo) continue;
                Vector3 pos = alvo.PosicaoMundo;
                alvosBussola[count++] = new AlvoBussolaColetado
                {
                    tipo = alvo.Tipo,
                    posicao = pos,
                    prioridade = alvo.Prioridade,
                    distancia2 = DistanciaHorizontalQuadrada(origem, pos),
                };
            }

            // Ordena por prioridade (maior primeiro) e depois por menor distância (insertion sort sem alocação).
            for (int i = 1; i < count; i++)
            {
                AlvoBussolaColetado atual = alvosBussola[i];
                int j = i - 1;
                while (j >= 0 && DeveVirAntes(atual, alvosBussola[j]))
                {
                    alvosBussola[j + 1] = alvosBussola[j];
                    j--;
                }
                alvosBussola[j + 1] = atual;
            }

            return count;
        }

        private static bool DeveVirAntes(in AlvoBussolaColetado a, in AlvoBussolaColetado b)
        {
            if (a.prioridade != b.prioridade) return a.prioridade > b.prioridade;
            return a.distancia2 < b.distancia2;
        }

        private static float DistanciaHorizontalQuadrada(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x;
            float dz = b.z - a.z;
            return dx * dx + dz * dz;
        }

        private static int ArredondarDistanciaBussola(float metros)
        {
            if (metros < 30f) return Mathf.Max(1, Mathf.RoundToInt(metros));
            if (metros < 100f) return Mathf.RoundToInt(metros / 5f) * 5;
            return Mathf.RoundToInt(metros / 10f) * 10;
        }

        private static Sprite IconeAlvoBussola(TipoAlvoBussola tipo)
        {
            switch (tipo)
            {
                case TipoAlvoBussola.Navio: return IconeTemaOuReserva("ic_navio", "vela");
                case TipoAlvoBussola.Aviao: return IconeTemaOuReserva("ic_aviao", "seta");
                case TipoAlvoBussola.Drop: return IconeTemaOuReserva("ic_drop", "ancora");
                default: return IconeTemaOuReserva("ic_ilha", "folha");
            }
        }

        private static Color CorAlvoBussola(TipoAlvoBussola tipo)
        {
            switch (tipo)
            {
                case TipoAlvoBussola.Navio: return TemaUI.Perigo;
                case TipoAlvoBussola.Drop: return TemaUI.BarraSede;
                case TipoAlvoBussola.Aviao: return TemaUI.TextoClaro;
                default: return TemaUI.Latao;
            }
        }
    }
}
