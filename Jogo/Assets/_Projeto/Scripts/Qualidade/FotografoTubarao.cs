using System;
using System.Collections;
using System.IO;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Frente 2-A (portão): fotografa uma SEQUÊNCIA do tubarão de uma câmera alta, fora da jangada:
    /// rodeando, atacando a borda (ataque forçado) e recuando depois de levar um golpe.
    /// Salva quadros em Capturas\tubarao-AAAAMMDD-HHMMSS\ (o fotografar-tubarao.ps1 monta o GIF e a prancha).
    /// Roda na cena de estresse pelo ExecutorNoPlay (Jogo.Ferramentas.FotografoAutomatico.TirarSequenciaTubarao).
    /// </summary>
    public class FotografoTubarao : TarefaDePlay
    {
        private const int Largura = 1170;
        private const int Altura = 540;
        private const float Intervalo = 0.2f;

        private IEnumerator Start()
        {
            string pasta = Path.Combine(PastaCapturas, "tubarao-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            yield return new WaitForSeconds(2f);

            Partida partida = Partida.Instancia;
            Jangada jangada = FindAnyObjectByType<Jangada>();
            Tubarao tubarao = FindAnyObjectByType<Tubarao>();
            Camera camera = Camera.main;
            if (partida == null || jangada == null || tubarao == null || camera == null)
            {
                Terminar(false, "faltou Partida, Jangada, Tubarao ou câmera na cena");
                yield break;
            }

            // Câmera do fotógrafo: sem controle do jogador e sem a mão; meio-dia sem chuva.
            JogadorControle controle = FindAnyObjectByType<JogadorControle>();
            if (controle != null) controle.enabled = false;
            foreach (Renderer desenho in camera.GetComponentsInChildren<Renderer>()) desenho.enabled = false;
            partida.Estado.horaDoDia = 0.45f;
            // Sem os andares provisórios da cena de estresse (eles tapam a água em volta).
            foreach (Transform filho in jangada.transform)
                if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(false);
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null)
            {
                tempestade.Relampagos = false;
                tempestade.Definir(0f, imediato: true);
            }

            Directory.CreateDirectory(pasta);
            var textura = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var leitura = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            int quadro = 0;
            try
            {
                // Aquecimento: a primeira renderização sai preta (shaders ainda compilando); descartada.
                int descartado = 0;
                Fotografar(camera, jangada, tubarao, textura, leitura, pasta, "0-aquecimento", ref descartado);
                File.Delete(Path.Combine(pasta, $"001_0-aquecimento_{tubarao.EstadoAtual}.png"));
                yield return new WaitForSeconds(1f);
                // 1. Rodeando (patrulha natural).
                for (float t = 0f; t < 12f; t += Intervalo)
                {
                    yield return new WaitForSeconds(Intervalo);
                    Fotografar(camera, jangada, tubarao, textura, leitura, pasta, "1-rodeando", ref quadro);
                }
                // 2. Ataque forçado (recua, acelera em linha reta e morde a borda sacudindo).
                tubarao.ForcarAtaqueAgora();
                for (float t = 0f; t < 14f; t += Intervalo)
                {
                    yield return new WaitForSeconds(Intervalo);
                    Fotografar(camera, jangada, tubarao, textura, leitura, pasta, "2-atacando", ref quadro);
                }
                // 3. Um golpe: tranco para trás e mergulho curto (com menos de 3 golpes ele volta a morder).
                tubarao.Atingir();
                for (float t = 0f; t < 3f; t += Intervalo)
                {
                    yield return new WaitForSeconds(Intervalo);
                    Fotografar(camera, jangada, tubarao, textura, leitura, pasta, "3-golpe", ref quadro);
                }
                // 4. Mais dois golpes (3 no total): foge mergulhando, some, nada para longe e volta a patrulhar.
                tubarao.Atingir();
                tubarao.Atingir();
                for (float t = 0f; t < 16f; t += Intervalo)
                {
                    yield return new WaitForSeconds(Intervalo);
                    Fotografar(camera, jangada, tubarao, textura, leitura, pasta, "4-fugindo", ref quadro);
                }
            }
            finally
            {
                textura.Release();
                Destroy(textura);
                Destroy(leitura);
            }

            Debug.Log($"[FotografoTubarao] {quadro} quadros em {pasta}");
            Terminar(quadro > 0, $"{quadro} quadros em {pasta}");
        }

        private static void Fotografar(Camera camera, Jangada jangada, Tubarao tubarao, RenderTexture textura,
            Texture2D leitura, string pasta, string fase, ref int quadro)
        {
            // Câmera que segue o tubarão: por fora do círculo, um pouco acima, olhando para ele com a
            // jangada ao fundo (mostra a barbatana, a inclinação nas curvas, o mergulho e as mordidas).
            Vector3 centro = jangada.CentroMundo;
            Vector3 alvo = tubarao.transform.position;
            Vector3 deFora = alvo - centro;
            deFora.y = 0f;
            deFora = deFora.sqrMagnitude > 0.01f ? deFora.normalized : Vector3.forward;
            Vector3 alvoSuperficie = new Vector3(alvo.x, Mathf.Max(alvo.y, -0.3f), alvo.z);
            Vector3 desejada = alvoSuperficie + deFora * 8f + Vector3.up * 5.5f;
            camera.transform.position = desejada;
            camera.transform.LookAt(Vector3.Lerp(alvoSuperficie, centro, 0.25f));

            var pedido = new RenderPipeline.StandardRequest { destination = textura };
            if (RenderPipeline.SupportsRenderRequest(camera, pedido)) RenderPipeline.SubmitRenderRequest(camera, pedido);
            else
            {
                RenderTexture antes = camera.targetTexture;
                camera.targetTexture = textura;
                camera.Render();
                camera.targetTexture = antes;
            }
            RenderTexture ativa = RenderTexture.active;
            RenderTexture.active = textura;
            leitura.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
            leitura.Apply();
            RenderTexture.active = ativa;

            quadro++;
            string nome = $"{quadro:000}_{fase}_{tubarao.EstadoAtual}.png";
            File.WriteAllBytes(Path.Combine(pasta, nome), leitura.EncodeToPNG());
        }
    }
}
