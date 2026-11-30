using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>Retorno de coleta: lista lateral reaproveitada (sem Destroy) e ícone voando até a barra.</summary>
    public partial class HUD
    {
        private const int MaximoColetas = 5;
        private const int MaximoVoadores = 8;
        private const float DuracaoVoo = 0.46f;

        private sealed class EntradaColeta
        {
            public string id;
            public int quantidade;
            public float tempo;
            public GameObject objeto;
            public RectTransform rect;
            public CanvasGroup grupo;
            public Image icone;
            public TextMeshProUGUI texto;
        }

        private sealed class IconeVoador
        {
            public bool ativo;
            public float tempo;
            public Vector2 inicio, controle, destino;
            public GameObject objeto;
            public RectTransform rect;
            public Image icone;
        }

        private RectTransform areaColetas;
        private readonly EntradaColeta[] poolColetas = new EntradaColeta[MaximoColetas];
        private readonly List<EntradaColeta> coletasAtivas = new List<EntradaColeta>(MaximoColetas);
        private readonly IconeVoador[] voadores = new IconeVoador[MaximoVoadores];
        private int proximoVoador;
        private float pulsoMochila;

        private void CriarColetas()
        {
            areaColetas = Novo("Coletas", dinamico, new Vector2(1f, 0.5f), new Vector2(-175f, 160f), new Vector2(310f, 360f));

            for (int i = 0; i < MaximoColetas; i++)
            {
                Image fundo = Placa("Coleta " + i, areaColetas, CimaMeio, Vector2.zero, new Vector2(300f, 54f), Superficie.Painel);
                Image icone = Icone("Icone", fundo.transform, new Vector2(0f, 0.5f), new Vector2(34f, 0f), 34f, "tabua", TemaUI.TextoClaro);
                TextMeshProUGUI texto = Texto("Texto", fundo.transform, Meio, new Vector2(24f, 0f), new Vector2(236f, 46f),
                    "", 22f, TemaUI.TextoClaro, false, TextAlignmentOptions.MidlineLeft, true);
                var grupo = fundo.gameObject.AddComponent<CanvasGroup>();
                grupo.blocksRaycasts = false;
                fundo.gameObject.SetActive(false);

                poolColetas[i] = new EntradaColeta
                {
                    objeto = fundo.gameObject,
                    rect = fundo.rectTransform,
                    grupo = grupo,
                    icone = icone,
                    texto = texto,
                };
            }

            for (int i = 0; i < MaximoVoadores; i++)
            {
                Image medalha = Placa("Voo coleta " + i, dinamico, Meio, Vector2.zero, new Vector2(56f, 56f), Superficie.Madeira);
                Image icone = Icone("Icone", medalha.transform, Meio, Vector2.zero, 36f, "tabua", TemaUI.TextoClaro);
                medalha.gameObject.SetActive(false);

                voadores[i] = new IconeVoador
                {
                    objeto = medalha.gameObject,
                    rect = medalha.rectTransform,
                    icone = icone,
                };
            }
        }

        private void MostrarColeta(string id, int quantidade)
        {
            LancarVoador(id);

            // Junta com uma entrada igual que ainda está visível.
            for (int i = 0; i < coletasAtivas.Count; i++)
            {
                EntradaColeta existente = coletasAtivas[i];
                if (existente.id != id || existente.tempo <= 0.5f) continue;
                existente.quantidade += quantidade;
                existente.tempo = 3f;
                existente.texto.text = TextoColeta(id, existente.quantidade);
                return;
            }

            EntradaColeta entrada = ObterEntradaColeta();
            entrada.id = id;
            entrada.quantidade = quantidade;
            entrada.tempo = 3f;
            entrada.icone.sprite = EstiloUI.Icone(id);
            entrada.texto.text = TextoColeta(id, quantidade);
            entrada.rect.anchoredPosition = new Vector2(0f, 12f);
            entrada.grupo.alpha = 1f;
            entrada.objeto.SetActive(true);
            coletasAtivas.Insert(0, entrada);
        }

        // "+1 Corda" é montado uma vez por item e quantidade; depois é reaproveitado (0 de lixo).
        private readonly Dictionary<(string id, int quantidade), string> textosColeta =
            new Dictionary<(string id, int quantidade), string>(64);
        private int versaoTextosColeta = -1;

        private string TextoColeta(string id, int quantidade)
        {
            if (versaoTextosColeta != Textos.Versao || textosColeta.Count >= 256)
            {
                versaoTextosColeta = Textos.Versao;
                textosColeta.Clear();
            }
            if (textosColeta.TryGetValue((id, quantidade), out string pronto)) return pronto;
            string novo = Textos.F("hud.coleta", quantidade, BancoItens.Nome(id));
            textosColeta.Add((id, quantidade), novo);
            return novo;
        }

        private EntradaColeta ObterEntradaColeta()
        {
            for (int i = 0; i < poolColetas.Length; i++)
            {
                if (!poolColetas[i].objeto.activeSelf) return poolColetas[i];
            }
            int ultimo = coletasAtivas.Count - 1;
            EntradaColeta reaproveitada = coletasAtivas[ultimo];
            coletasAtivas.RemoveAt(ultimo);
            return reaproveitada;
        }

        private void LancarVoador(string id)
        {
            IconeVoador voador = voadores[proximoVoador];
            proximoVoador = (proximoVoador + 1) % voadores.Length;

            Vector2 destino = new Vector2(0f, -450f);
            if (slotMochila != null)
            {
                Vector3 local = dinamico.InverseTransformPoint(slotMochila.rectTransform.position);
                destino = new Vector2(local.x, local.y);
            }

            // Arco suave saindo da mira; pequenos desvios separam itens de um mesmo barril.
            float lado = ((proximoVoador % 3) - 1) * 85f + 45f;
            voador.ativo = true;
            voador.tempo = 0f;
            voador.inicio = Vector2.zero;
            voador.destino = destino;
            voador.controle = new Vector2(destino.x * 0.5f + lado, 90f);
            voador.icone.sprite = EstiloUI.Icone(id);
            voador.rect.anchoredPosition = Vector2.zero;
            voador.rect.localScale = Vector3.one * 0.65f;
            voador.objeto.SetActive(true);
        }

        private void AtualizarColetas()
        {
            float dt = Time.unscaledDeltaTime;

            for (int i = coletasAtivas.Count - 1; i >= 0; i--)
            {
                EntradaColeta coleta = coletasAtivas[i];
                coleta.tempo -= dt;
                if (coleta.tempo <= 0f)
                {
                    coleta.objeto.SetActive(false);
                    coletasAtivas.RemoveAt(i);
                }
            }

            float fator = 1f - Mathf.Exp(-14f * dt);
            for (int i = 0; i < coletasAtivas.Count; i++)
            {
                EntradaColeta coleta = coletasAtivas[i];
                Vector2 alvo = new Vector2(0f, -34f - i * 62f);
                coleta.rect.anchoredPosition = Vector2.Lerp(coleta.rect.anchoredPosition, alvo, fator);
                coleta.grupo.alpha = Mathf.Clamp01(coleta.tempo / 0.45f);
            }

            for (int i = 0; i < voadores.Length; i++)
            {
                IconeVoador v = voadores[i];
                if (!v.ativo) continue;
                v.tempo += dt;
                float t = Mathf.Clamp01(v.tempo / DuracaoVoo);
                float u = t * t * (3f - 2f * t);
                float inv = 1f - u;
                v.rect.anchoredPosition = inv * inv * v.inicio + 2f * inv * u * v.controle + u * u * v.destino;
                float escala = t < 0.4f ? Mathf.Lerp(0.65f, 1.15f, t / 0.4f) : Mathf.Lerp(1.15f, 0.55f, (t - 0.4f) / 0.6f);
                v.rect.localScale = new Vector3(escala, escala, 1f);
                if (t >= 1f)
                {
                    v.ativo = false;
                    v.objeto.SetActive(false);
                    pulsoMochila = 1f;
                }
            }

            if (pulsoMochila > 0f && slotMochila != null)
            {
                // Pulsa só o ícone: a escala do botão é do RespostaBotaoUI (toque), e as duas não brigam.
                if (iconePulsoMochila == null)
                {
                    Transform icone = slotMochila.transform.Find("Icone");
                    iconePulsoMochila = icone != null ? icone : slotMochila.transform;
                }
                pulsoMochila = Mathf.Max(0f, pulsoMochila - dt * 6.5f);
                float escala = 1f + Mathf.Sin(pulsoMochila * Mathf.PI) * 0.22f;
                iconePulsoMochila.localScale = new Vector3(escala, escala, 1f);
            }
        }

        private Transform iconePulsoMochila;
    }
}
