using System;
using System.Collections;
using System.IO;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Tira os prints das 6 vistas de referência (seção 4.10 do plano) com o jogo rodando:
    /// posiciona a câmera, ajusta a hora do dia, liga/desliga a chuva e os andares provisórios
    /// da cena de estresse, renderiza em 2340×1080 (tela do S24 FE deitada) e salva PNG em
    /// Capturas\AAAAMMDD-HHMMSS\ (e uma cópia em Capturas\ultimas\).
    /// Roda pelo Editor/ExecutorNoPlay.cs (menu do FotografoAutomatico ou ferramentas\fotografar.ps1).
    /// Os prints não têm a interface (HUD): mostram só o mundo, para avaliar o visual.
    /// </summary>
    public class FotografoVistas : TarefaDePlay
    {
        public const int Largura = 2340;
        public const int Altura = 1080;

        private struct Vista
        {
            public string arquivo;
            public float hora;      // 0 = meia-noite, 0,5 = meio-dia, 0,75 = pôr do sol
            public bool chuva;
            public bool andares;
        }

        // A ordem e os nomes seguem a seção 4.10 do plano.
        private static readonly Vista[] Vistas =
        {
            new Vista { arquivo = "01-conves-meio-dia", hora = 0.5f },
            new Vista { arquivo = "02-ilha-por-do-sol", hora = 0.74f },
            new Vista { arquivo = "03-noite-na-jangada", hora = 0.02f },
            new Vista { arquivo = "04-mergulho", hora = 0.5f },
            new Vista { arquivo = "05-tempestade", hora = 0.56f, chuva = true },
            new Vista { arquivo = "06-jangada-de-fora", hora = 0.62f, andares = true },
        };

        private IEnumerator Start()
        {
            string pasta = Path.Combine(PastaCapturas, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            // Espera a cena de estresse se montar e a água assentar.
            yield return new WaitForSeconds(2f);

            Partida partida = Partida.Instancia;
            Jangada jangada = FindAnyObjectByType<Jangada>();
            Camera camera = Camera.main;
            if (partida == null || jangada == null || camera == null)
            {
                Terminar(false, "faltou Partida, Jangada ou câmera na cena");
                yield break;
            }

            // A câmera passa a ser do fotógrafo: o jogador para de mexer nela, e a mão/ferramenta some.
            JogadorControle controle = FindAnyObjectByType<JogadorControle>();
            if (controle != null) controle.enabled = false;
            foreach (Renderer desenho in camera.GetComponentsInChildren<Renderer>()) desenho.enabled = false;

            ParticleSystem chuva = ProcurarChuva();
            Ilha ilha = FindAnyObjectByType<Ilha>();
            Directory.CreateDirectory(pasta);
            var textura = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            int salvas = 0;

            foreach (Vista vista in Vistas)
            {
                partida.Estado.horaDoDia = vista.hora;
                MostrarChuva(chuva, vista.chuva);
                MostrarAndares(jangada, vista.andares);
                // Alguns quadros para o ciclo do dia aplicar a luz e a chuva começar a cair.
                for (int i = 0; i < 4; i++)
                {
                    yield return null;
                    PosicionarCamera(camera, vista.arquivo, jangada, ilha);
                }
                if (vista.chuva) yield return new WaitForSeconds(1f);
                PosicionarCamera(camera, vista.arquivo, jangada, ilha);

                Renderizar(camera, textura);
                File.WriteAllBytes(Path.Combine(pasta, vista.arquivo + ".png"), LerPng(textura));
                salvas++;
            }

            textura.Release();
            Destroy(textura);

            // Cópia em "ultimas", para achar sempre no mesmo lugar.
            string ultimas = Path.Combine(PastaCapturas, "ultimas");
            if (Directory.Exists(ultimas)) Directory.Delete(ultimas, true);
            Directory.CreateDirectory(ultimas);
            foreach (string arquivo in Directory.GetFiles(pasta, "*.png")) File.Copy(arquivo, Path.Combine(ultimas, Path.GetFileName(arquivo)));

            Debug.Log($"[FotografoVistas] {salvas} prints salvos em {pasta}");
            Terminar(salvas == Vistas.Length, $"{salvas} prints em {pasta}");
        }

        /// <summary>Onde fica a câmera em cada vista, a partir do centro e da frente da jangada.</summary>
        private static void PosicionarCamera(Camera camera, string vista, Jangada jangada, Ilha ilha)
        {
            Vector3 centro = jangada.CentroMundo;
            Vector3 frente = jangada.transform.forward;
            frente.y = 0f;
            frente.Normalize();
            Vector3 lado = Quaternion.Euler(0f, 90f, 0f) * frente;
            Vector3 posicao;
            Vector3 alvo;

            switch (vista)
            {
                case "01-conves-meio-dia":
                    posicao = centro + Quaternion.Euler(0f, 30f, 0f) * frente * 6f + Vector3.up * 1.7f;
                    alvo = posicao + Quaternion.Euler(0f, 30f, 0f) * frente * 20f + Vector3.down * 2.5f;
                    break;
                case "02-ilha-por-do-sol":
                    Vector3 paraIlha = ilha != null ? ilha.transform.position - centro : frente;
                    paraIlha.y = 0f;
                    paraIlha.Normalize();
                    posicao = centro + paraIlha * 7f + Vector3.up * 2f;
                    alvo = (ilha != null ? ilha.transform.position : centro + paraIlha * 100f) + Vector3.up * 5f;
                    break;
                case "03-noite-na-jangada":
                    posicao = centro - frente * 5f + Vector3.up * 1.7f;
                    alvo = centro + frente * 4f + Vector3.up * 0.4f;
                    break;
                case "04-mergulho":
                    posicao = centro + frente * 10f + Vector3.down * 3f;
                    alvo = centro + Vector3.down * 0.5f;
                    break;
                case "06-jangada-de-fora":
                    posicao = centro + (frente + lado).normalized * 28f + Vector3.up * 12f;
                    alvo = centro + Vector3.up * 2f;
                    break;
                default: // 05-tempestade
                    posicao = centro + frente * 6f + Vector3.up * 1.7f;
                    alvo = posicao + frente * 20f + Vector3.down * 1.5f;
                    break;
            }
            camera.transform.SetPositionAndRotation(posicao, Quaternion.LookRotation(alvo - posicao));
        }

        private static void Renderizar(Camera camera, RenderTexture textura)
        {
            var pedido = new RenderPipeline.StandardRequest { destination = textura };
            if (RenderPipeline.SupportsRenderRequest(camera, pedido))
            {
                RenderPipeline.SubmitRenderRequest(camera, pedido);
                return;
            }
            RenderTexture antes = camera.targetTexture;
            camera.targetTexture = textura;
            camera.Render();
            camera.targetTexture = antes;
        }

        private static byte[] LerPng(RenderTexture textura)
        {
            RenderTexture antes = RenderTexture.active;
            RenderTexture.active = textura;
            var leitura = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            leitura.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
            leitura.Apply();
            RenderTexture.active = antes;
            byte[] png = leitura.EncodeToPNG();
            Destroy(leitura);
            return png;
        }

        private static ParticleSystem ProcurarChuva()
        {
            foreach (ParticleSystem sistema in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sistema.name.StartsWith("Chuva")) return sistema;
            }
            return null;
        }

        private static void MostrarChuva(ParticleSystem chuva, bool mostrar)
        {
            if (chuva == null) return;
            if (mostrar && !chuva.isPlaying) chuva.Play();
            if (!mostrar)
            {
                chuva.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private static void MostrarAndares(Jangada jangada, bool mostrar)
        {
            foreach (Transform filho in jangada.transform)
            {
                if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(mostrar);
            }
        }
    }
}
