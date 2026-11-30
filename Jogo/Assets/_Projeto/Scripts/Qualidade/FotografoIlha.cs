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
    /// Fotografa a ilha temática (E5 em diante) no jogo de verdade: sobe o nível, traz a ilha para perto
    /// (SistemaIlhas.TrazerParaPerto), espera a cena aditiva carregar e ligar, e tira prints de vários
    /// ângulos em volta dela ao meio-dia e ao entardecer. Salva em Capturas\ilha-AAAAMMDD-HHMMSS\.
    /// </summary>
    public class FotografoIlha : TarefaDePlay
    {
        private const int Largura = 2340;
        private const int Altura = 1080;

        private IEnumerator Start()
        {
            string pasta = Path.Combine(PastaCapturas, "ilha-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            yield return new WaitForSeconds(2f);

            Partida partida = Partida.Instancia;
            Jangada jangada = FindAnyObjectByType<Jangada>();
            Camera camera = Camera.main;
            if (partida == null || jangada == null || camera == null)
            {
                Terminar(false, "faltou Partida, Jangada ou câmera");
                yield break;
            }
            JogadorControle controle = FindAnyObjectByType<JogadorControle>();
            if (controle != null) controle.enabled = false;
            // A mão some das fotos da ilha e volta só na foto 21 (tocha na mão).
            Renderer[] mao = camera.GetComponentsInChildren<Renderer>();
            foreach (Renderer desenho in mao) desenho.enabled = false;
            // O enquadramento da mão (A8-02) depende da proporção: a da foto, não a da janela do editor.
            camera.aspect = (float)Largura / Altura;
            foreach (Transform filho in jangada.transform)
                if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(false);
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null) { tempestade.Relampagos = false; tempestade.Definir(0f, imediato: true); }
            partida.Invencivel = true;
            // Perfil de qualidade da foto (fotografar-ilha.ps1 -Perfil Baixo|Medio|Alto): o plano pede conferir o Baixo.
            string perfilFoto = Environment.GetEnvironmentVariable("JOGO_PERFIL_FOTO");
            if (!string.IsNullOrEmpty(perfilFoto) && GerenciadorQualidade.Instancia != null)
            {
                int nivel = perfilFoto == "Baixo" ? 0 : perfilFoto == "Medio" ? 1 : 2;
                GerenciadorQualidade.Instancia.DefinirModo(false, nivel);
                Debug.Log($"[FotografoIlha] perfil fixo: {perfilFoto}");
            }
            partida.Estado.horaDoDia = 0.45f;

            // Qual ilha (fotografar-ilha.ps1 -Bioma caverna); sem nada, a próxima da fila.
            string biomaAlvo = Environment.GetEnvironmentVariable("JOGO_BIOMA_FOTO");
            int nivelAlvo = 3;
            if (!string.IsNullOrEmpty(biomaAlvo))
            {
                BiomaDefinicao def = Resources.Load<BiomaDefinicao>("Biomas/" + biomaAlvo);
                if (def == null) { Terminar(false, $"não achei Resources/Biomas/{biomaAlvo}"); yield break; }
                nivelAlvo = Mathf.Max(nivelAlvo, def.nivelMinimo);
                Debug.Log($"[FotografoIlha] bioma pedido: {biomaAlvo} (nível {nivelAlvo})");
            }

            // Nível alto o bastante e a ilha perto.
            var progressao = Jogo.Progressao.SistemaProgressao.Instancia;
            for (int i = 0; i < 40 && progressao != null && progressao.Nivel < nivelAlvo; i++)
                progressao.GanharXP("fotografo", Mathf.Max(1, progressao.XPProximoNivel - progressao.XP));
            float espera = 10f;
            while (SistemaIlhas.Instancia == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            if (SistemaIlhas.Instancia == null) { Terminar(false, "sem SistemaIlhas (falta BiomaDefinicao em Resources/Biomas?)"); yield break; }
            if (!SistemaIlhas.Instancia.TrazerParaPerto(biomaAlvo)) { Terminar(false, $"não consegui trazer a ilha {biomaAlvo}"); yield break; }

            espera = 40f;
            Vector3 centro = default;
            float raio = 0f;
            while (espera > 0f && !SistemaIlhas.IlhaCarregada(out centro, out raio)) { espera -= Time.deltaTime; yield return null; }
            if (raio <= 0f) { Terminar(false, "a ilha não carregou em 40 s"); yield break; }
            espera = 20f;
            while (!SistemaIlhas.IlhaPronta && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(1f); // água assentando
            Debug.Log($"[FotografoIlha] ilha carregada em {centro}, raio {raio:0.0} m");

            Directory.CreateDirectory(pasta);
            var textura = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var leitura = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            int fotos = 0;
            try
            {
                // Aquecimento (primeira renderização sai incompleta).
                Fotografar(camera, textura, leitura, null);
                float[] horas = { 0.45f, 0.72f };
                for (int h = 0; h < horas.Length; h++)
                {
                    partida.Estado.horaDoDia = horas[h];
                    for (int a = 0; a < 4; a++)
                    {
                        if (SistemaIlhas.IlhaCarregada(out Vector3 c, out float r)) { centro = c; raio = r; }
                        float angulo = a * 90f + 30f;
                        Vector3 direcao = Quaternion.Euler(0f, angulo, 0f) * Vector3.forward;
                        Vector3 posicao = centro + direcao * (raio + 28f) + Vector3.up * 9f;
                        camera.transform.position = posicao;
                        camera.transform.LookAt(centro + Vector3.up * 3f);
                        for (int q = 0; q < 4; q++) yield return null;
                        DynamicGI.UpdateEnvironment();
                        Fotografar(camera, textura, leitura, Path.Combine(pasta, $"{h}{a}_ilha_{(h == 0 ? "meio-dia" : "entardecer")}_{a}.png"));
                        fotos++;
                    }
                }
                // Vista de dentro, na clareira (altura de jogador).
                partida.Estado.horaDoDia = 0.45f;
                // Bloco A: a ilha pode trazer um filho vazio "PontoFotoDentro" com o enquadramento certo
                // (ex.: no Vulcão, a subida e a cratera); sem ele, vale a clareira perto do centro.
                GameObject pontoDentro = GameObject.Find("PontoFotoDentro");
                if (pontoDentro != null)
                {
                    camera.transform.SetPositionAndRotation(pontoDentro.transform.position, pontoDentro.transform.rotation);
                }
                else
                {
                    camera.transform.position = centro + new Vector3(4f, 3.2f, -6f);
                    camera.transform.LookAt(centro + new Vector3(0f, 2f, 4f));
                }
                for (int q = 0; q < 4; q++) yield return null;
                Fotografar(camera, textura, leitura, Path.Combine(pasta, "20_ilha_de_dentro.png"));
                fotos++;

                // Bloco A (portão): na Caverna, a mesma vista com a tocha da mão (prefab TochaEquipada + LuzTocha,
                // a única luz de verdade da Caverna), para conferir chama, halo e alcance da luz.
                if (string.Equals(biomaAlvo, "caverna", StringComparison.OrdinalIgnoreCase))
                {
                    // A8-01: a tocha vai para a MÃO do jogador, pelo mesmo caminho do jogo (inventário + seleção).
                    // Antes ela era presa direto na câmera, com os braços desligados, e aparecia solta no ar.
                    FerramentasJogador ferramentas = FindAnyObjectByType<FerramentasJogador>();
                    partida.Inventario.Adicionar("tocha", 1);
                    if (ferramentas != null) ferramentas.Selecionar("tocha");
                    foreach (Renderer desenho in mao) if (desenho != null) desenho.enabled = true;
                    yield return new WaitForSeconds(1.2f); // troca de ferramenta concluída e chama já acesa
                    Fotografar(camera, textura, leitura, Path.Combine(pasta, "21_caverna_tocha_na_mao.png"));
                    fotos++;
                    Transform naMao = ferramentas != null ? ferramentas.PontoDaFerramenta("tocha") : null;
                    Debug.Log($"[FotografoIlha] 21: tocha selecionada={(ferramentas != null && ferramentas.Selecionada == "tocha")}, " +
                              $"visível={(naMao != null && naMao.gameObject.activeInHierarchy)}, " +
                              $"ponto da mão na tela={(naMao != null ? camera.WorldToViewportPoint(naMao.position).ToString("0.00") : "?")}");
                    if (ferramentas != null) ferramentas.Selecionar("gancho");
                    foreach (Renderer desenho in mao) if (desenho != null) desenho.enabled = false;
                }
            }
            finally
            {
                textura.Release();
                Destroy(textura);
                Destroy(leitura);
            }
            Debug.Log($"[FotografoIlha] {fotos} fotos em {pasta}");
            Terminar(fotos > 0, $"{fotos} fotos em {pasta}");
        }

        /// <summary>
        /// M5-01: estimativa das chamadas de desenho do quadro (no Unity sem janela os contadores do Profiler ficam
        /// em zero): cada renderizador ligado, na máscara e no campo da câmera, respeitando a distância de corte por
        /// camada (camada 8 "Detalhe"), conta um por material; sombra conta à parte até a distância de sombra.
        /// Indicador no PC para comparar antes/depois; o número que vale é o do S24 FE.
        /// </summary>
        private static void EstimarChamadas(Camera camera, out int chamadas, out int sombras, out int triangulos)
        {
            chamadas = sombras = triangulos = 0;
            Plane[] planos = GeometryUtility.CalculateFrustumPlanes(camera);
            float[] corte = camera.layerCullDistances;
            float distanciaSombra = QualitySettings.shadowDistance;
            Vector3 olho = camera.transform.position;
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                Bounds limites = r.bounds;
                float distancia = Mathf.Sqrt(limites.SqrDistance(olho));
                float limiteCamada = corte != null && corte.Length > r.gameObject.layer ? corte[r.gameObject.layer] : 0f;
                if (limiteCamada > 0f && distancia > limiteCamada) continue;
                if (distancia > camera.farClipPlane) continue;
                int materiais = Mathf.Max(1, r.sharedMaterials.Length);
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off && distancia <= distanciaSombra) sombras += materiais;
                if (!GeometryUtility.TestPlanesAABB(planos, limites)) continue;
                chamadas += materiais;
                Mesh malha = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                triangulos += Triangulos(malha);
            }
        }

        // GetIndexCount não aloca e funciona com malha não legível (o .triangles falharia).
        private static int Triangulos(Mesh malha)
        {
            if (malha == null) return 0;
            long indices = 0;
            for (int i = 0; i < malha.subMeshCount; i++) indices += malha.GetIndexCount(i);
            return (int)(indices / 3);
        }

        private static void Fotografar(Camera camera, RenderTexture textura, Texture2D leitura, string arquivo)
        {
            var pedido = new RenderPipeline.StandardRequest { destination = textura };
            if (RenderPipeline.SupportsRenderRequest(camera, pedido)) RenderPipeline.SubmitRenderRequest(camera, pedido);
            else
            {
                RenderTexture antes = camera.targetTexture;
                camera.targetTexture = textura;
                camera.Render();
                camera.targetTexture = antes;
            }
            if (arquivo == null) return;
            EstimarChamadas(camera, out int chamadas, out int sombras, out int triangulos);
            Debug.Log($"[FotografoIlha] {Path.GetFileNameWithoutExtension(arquivo)}: chamadas ~{chamadas} (+{sombras} de sombra) · triângulos ~{triangulos / 1000}k");
            RenderTexture ativa = RenderTexture.active;
            RenderTexture.active = textura;
            leitura.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
            leitura.Apply();
            RenderTexture.active = ativa;
            File.WriteAllBytes(arquivo, leitura.EncodeToPNG());
        }
    }
}
