using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Efeitos
{
    /// <summary>
    /// Materiais, texturas e malhas simples compartilhadas pelos efeitos do M2-03
    /// (sinalizador, avião, drop, puzzles, farol e bote de resgate).
    ///
    /// Tudo é criado sob demanda uma única vez e reaproveitado entre todos os emissores:
    /// - parte do material já incluído em <see cref="CatalogoEfeitos"/> para evitar stripping de shaders no Android;
    /// - zero instância de material por objeto (cores variáveis usam MaterialPropertyBlock);
    /// - malhas minúsculas (2 a 52 triângulos) e sem Light dinâmico.
    /// </summary>
    public static class RecursosEfeitos
    {
        public static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int IdColor = Shader.PropertyToID("_Color");
        public static readonly int IdCorBase = Shader.PropertyToID("_CorBase");
        public static readonly int IdCorBrilho = Shader.PropertyToID("_CorBrilho");
        public static readonly int IdIntensidade = Shader.PropertyToID("_Intensidade");

        private static Texture2D texturaNuvemReserva;
        private static Texture2D texturaFeixeSuave;

        private static Material matParticulaAlpha;
        private static Material matParticulaAditiva;
        private static Material matFeixeFarol;
        private static Material matEmissivo;

        private static Mesh malhaQuad;
        private static Mesh malhaOctaedro;
        private static Mesh malhaAnel;
        private static Mesh malhaConeFarol;

        private static Camera cameraPrincipalCache;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            texturaNuvemReserva = null;
            texturaFeixeSuave = null;
            matParticulaAlpha = null;
            matParticulaAditiva = null;
            matFeixeFarol = null;
            matEmissivo = null;
            malhaQuad = null;
            malhaOctaedro = null;
            malhaAnel = null;
            malhaConeFarol = null;
            cameraPrincipalCache = null;
        }

        /// <summary>Retorna a câmera principal em cache (sem custo de FindGameObjectWithTag por quadro).</summary>
        public static Camera ObterCameraPrincipal()
        {
            if (cameraPrincipalCache == null || !cameraPrincipalCache.isActiveAndEnabled)
                cameraPrincipalCache = Camera.main;
            return cameraPrincipalCache;
        }

        /// <summary>
        /// Material compartilhado de partícula suave com transparência alpha.
        /// Reaproveita o material já compilado de <see cref="CatalogoEfeitos.fumacaGrelha"/> quando presente.
        /// </summary>
        public static Material ObterMaterialParticulaAlpha()
        {
            if (matParticulaAlpha != null) return matParticulaAlpha;

            Material existente = ObterMaterialBaseCatalogo();
            if (existente != null)
            {
                matParticulaAlpha = existente;
                return matParticulaAlpha;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            matParticulaAlpha = new Material(shader)
            {
                name = "M2_ParticulaAlpha",
                hideFlags = HideFlags.DontSave,
            };
            ConfigurarBlendParticula(matParticulaAlpha, aditivo: false, cullOff: false);
            Texture2D tex = ObterTexturaNuvemReserva();
            matParticulaAlpha.SetTexture("_BaseMap", tex);
            matParticulaAlpha.mainTexture = tex;
            matParticulaAlpha.SetColor(IdBaseColor, Color.white);
            matParticulaAlpha.SetColor(IdColor, Color.white);
            return matParticulaAlpha;
        }

        /// <summary>
        /// Material compartilhado de brilho/faísca aditivo (sem sombras, sem escrita em profundidade).
        /// Clona o material base do catálogo mantendo o mesmo shader e keywords (seguro no Android).
        /// </summary>
        public static Material ObterMaterialParticulaAditiva()
        {
            if (matParticulaAditiva != null) return matParticulaAditiva;

            Material baseMat = ObterMaterialParticulaAlpha();
            matParticulaAditiva = new Material(baseMat)
            {
                name = "M2_ParticulaAditiva",
                hideFlags = HideFlags.DontSave,
            };
            ConfigurarBlendParticula(matParticulaAditiva, aditivo: true, cullOff: true);
            matParticulaAditiva.SetColor(IdBaseColor, Color.white);
            matParticulaAditiva.SetColor(IdColor, Color.white);
            matParticulaAditiva.renderQueue = (int)RenderQueue.Transparent + 12;
            return matParticulaAditiva;
        }

        /// <summary>
        /// Material aditivo único para o cone volumétrico leve do Farol de Resgate (1 draw call).
        /// </summary>
        public static Material ObterMaterialFeixeFarol()
        {
            if (matFeixeFarol != null) return matFeixeFarol;

            Material baseMat = ObterMaterialParticulaAlpha();
            matFeixeFarol = new Material(baseMat)
            {
                name = "M2_FeixeFarol",
                hideFlags = HideFlags.DontSave,
            };
            ConfigurarBlendParticula(matFeixeFarol, aditivo: true, cullOff: true);
            Texture2D tex = ObterTexturaFeixeSuave();
            matFeixeFarol.SetTexture("_BaseMap", tex);
            matFeixeFarol.mainTexture = tex;
            matFeixeFarol.SetColor(IdBaseColor, new Color(1.00f, 0.90f, 0.58f, 1f));
            matFeixeFarol.SetColor(IdColor, new Color(1.00f, 0.90f, 0.58f, 1f));
            matFeixeFarol.renderQueue = (int)RenderQueue.Transparent + 15;
            return matFeixeFarol;
        }

        /// <summary>Material compartilhado <c>Jogo/Emissivo</c> para núcleos luminosos (cores via MaterialPropertyBlock).</summary>
        public static Material ObterMaterialEmissivo()
        {
            if (matEmissivo != null) return matEmissivo;

            Shader shader = Shader.Find("Jogo/Emissivo")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            matEmissivo = new Material(shader)
            {
                name = "M2_EmissivoCompartilhado",
                hideFlags = HideFlags.DontSave,
            };
            matEmissivo.SetColor(IdCorBase, new Color(1f, 0.86f, 0.48f, 1f));
            matEmissivo.SetColor(IdCorBrilho, Color.white);
            matEmissivo.SetFloat(IdIntensidade, 2.2f);
            matEmissivo.SetFloat("_RuidoForca", 0.15f);
            matEmissivo.SetFloat("_PulsoVelocidade", 0f);
            matEmissivo.SetFloat("_PulsoAmplitude", 0f);
            matEmissivo.SetFloat("_BordaForca", 0.35f);
            return matEmissivo;
        }

        /// <summary>Desliga sombras, probes e motion vectors num renderizador de efeito barato.</summary>
        public static void ConfigurarRendererBarato(Renderer renderer, Material material)
        {
            if (renderer == null) return;
            if (material != null) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        /// <summary>Desloca partículas vivas em espaço mundial quando a <see cref="OrigemFlutuante"/> recentra.</summary>
        public static void DeslocarParticulas(ParticleSystem ps, Vector3 deslocamento, ref ParticleSystem.Particle[] buffer)
        {
            if (ps == null || ps.particleCount <= 0) return;
            if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) return;

            int capacidade = Mathf.Max(ps.main.maxParticles, 12);
            if (buffer == null || buffer.Length < capacidade)
                buffer = new ParticleSystem.Particle[capacidade];

            int quantidade = ps.GetParticles(buffer);
            for (int i = 0; i < quantidade; i++)
                buffer[i].position += deslocamento;
            ps.SetParticles(buffer, quantidade);
        }

        // ---------- Malhas simples compartilhadas ----------

        /// <summary>Quad 1×1 centrado na origem (2 triângulos) para halos e clarões billboard.</summary>
        public static Mesh MalhaQuadBillboard()
        {
            if (malhaQuad != null) return malhaQuad;

            var m = new Mesh { name = "M2_QuadBillboard", hideFlags = HideFlags.DontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            malhaQuad = m;
            return malhaQuad;
        }

        /// <summary>Octaedro leve de raio 0,5 (8 triângulos) para núcleos luminosos e projéteis de efeito.</summary>
        public static Mesh MalhaOctaedro()
        {
            if (malhaOctaedro != null) return malhaOctaedro;

            const float r = 0.5f;
            var verts = new[]
            {
                new Vector3(0f,  r, 0f),
                new Vector3(0f, -r, 0f),
                new Vector3( r, 0f, 0f),
                new Vector3(-r, 0f, 0f),
                new Vector3(0f, 0f,  r),
                new Vector3(0f, 0f, -r),
            };
            var tris = new[]
            {
                0, 4, 2,  0, 2, 5,  0, 5, 3,  0, 3, 4,
                1, 2, 4,  1, 5, 2,  1, 3, 5,  1, 4, 3,
            };
            var uvs = new Vector2[verts.Length];
            var cores = new Color[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                uvs[i] = new Vector2(0.5f, 0.5f);
                cores[i] = Color.white;
            }

            var m = new Mesh { name = "M2_Octaedro", hideFlags = HideFlags.DontSave };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cores;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            malhaOctaedro = m;
            return malhaOctaedro;
        }

        /// <summary>Anel plano fino no plano XZ (raio interno 0,72, externo 1,00; 32 triângulos) para pulso de erro.</summary>
        public static Mesh MalhaAnel()
        {
            if (malhaAnel != null) return malhaAnel;

            const int segs = 16;
            const float rIn = 0.72f;
            const float rOut = 1.00f;
            var verts = new Vector3[segs * 2];
            var uvs = new Vector2[segs * 2];
            var cores = new Color[segs * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i < segs; i++)
            {
                float ang = i / (float)segs * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                int vi = i * 2;
                verts[vi] = new Vector3(c * rIn, 0f, s * rIn);
                verts[vi + 1] = new Vector3(c * rOut, 0f, s * rOut);
                uvs[vi] = new Vector2(0.5f, 0.5f);
                uvs[vi + 1] = new Vector2(0.5f, 0.5f);
                cores[vi] = new Color(1f, 1f, 1f, 0.35f);
                cores[vi + 1] = new Color(1f, 1f, 1f, 1f);

                int next = ((i + 1) % segs) * 2;
                int ti = i * 6;
                tris[ti] = vi;
                tris[ti + 1] = next;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 1;
                tris[ti + 4] = next;
                tris[ti + 5] = next + 1;
            }

            var m = new Mesh { name = "M2_AnelErro", hideFlags = HideFlags.DontSave };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cores;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            malhaAnel = m;
            return malhaAnel;
        }

        /// <summary>
        /// Cone de luz volumétrico leve do Farol de Resgate em uma única malha (1 draw call):
        /// combina casca externa suave + núcleo coaxial no mesmo mesh (52 triângulos totais),
        /// apontando para +Z a partir da lâmpada até 38 m, com fade suave nas pontas por cor de vértice.
        /// </summary>
        public static Mesh MalhaConeFarol()
        {
            if (malhaConeFarol != null) return malhaConeFarol;

            const int segsExterno = 14;
            const int segsInterno = 12;
            const float inicioZ = 0.22f;
            const float comprimentoExterno = 38f;
            const float comprimentoInterno = 28f;
            const float inclinacaoY = -1.8f; // leve caimento para varrer o mar à frente

            int totalVerts = (segsExterno + 1) * 2 + (segsInterno + 1) * 2;
            int totalTris = (segsExterno + segsInterno) * 6;

            var verts = new Vector3[totalVerts];
            var uvs = new Vector2[totalVerts];
            var cores = new Color[totalVerts];
            var tris = new int[totalTris];

            int vCursor = 0;
            int tCursor = 0;

            AdicionarCamadaCone(verts, uvs, cores, tris, ref vCursor, ref tCursor,
                segsExterno, inicioZ, comprimentoExterno, 0.24f, 5.6f, inclinacaoY, 0.26f);

            AdicionarCamadaCone(verts, uvs, cores, tris, ref vCursor, ref tCursor,
                segsInterno, inicioZ, comprimentoInterno, 0.14f, 2.6f, inclinacaoY * 0.72f, 0.30f);

            var m = new Mesh { name = "M2_ConeFarol", hideFlags = HideFlags.DontSave };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cores;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            malhaConeFarol = m;
            return malhaConeFarol;
        }

        private static void AdicionarCamadaCone(
            Vector3[] verts, Vector2[] uvs, Color[] cores, int[] tris,
            ref int vCursor, ref int tCursor,
            int segs, float z0, float z1, float r0, float r1, float quedaY, float alfaBase)
        {
            int inicio = vCursor;
            Color corBase = new Color(1f, 0.96f, 0.78f, alfaBase);
            Color corPonta = new Color(1f, 0.84f, 0.45f, 0f);

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);

                verts[vCursor] = new Vector3(c * r0, s * r0, z0);
                uvs[vCursor] = new Vector2(u, 0f);
                cores[vCursor] = corBase;

                verts[vCursor + 1] = new Vector3(c * r1, s * r1 + quedaY, z1);
                uvs[vCursor + 1] = new Vector2(u, 1f);
                cores[vCursor + 1] = corPonta;

                vCursor += 2;
            }

            for (int i = 0; i < segs; i++)
            {
                int a = inicio + i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;

                tris[tCursor++] = a;
                tris[tCursor++] = b;
                tris[tCursor++] = c;
                tris[tCursor++] = c;
                tris[tCursor++] = b;
                tris[tCursor++] = d;
            }
        }

        // ---------- Internos ----------

        private static Material ObterMaterialBaseCatalogo()
        {
            CatalogoEfeitos catalogo = CatalogoEfeitos.Atual;
            if (catalogo == null) return null;

            GameObject origem = catalogo.fumacaGrelha != null ? catalogo.fumacaGrelha : catalogo.vaporPurificador;
            if (origem == null) return null;

            ParticleSystemRenderer psr = origem.GetComponent<ParticleSystemRenderer>();
            return psr != null ? psr.sharedMaterial : null;
        }

        private static void ConfigurarBlendParticula(Material mat, bool aditivo, bool cullOff)
        {
            if (mat == null) return;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", aditivo ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(aditivo ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)(cullOff ? CullMode.Off : CullMode.Back));
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Texture2D ObterTexturaNuvemReserva()
        {
            if (texturaNuvemReserva != null) return texturaNuvemReserva;

            const int tam = 32;
            var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "M2_NuvemReserva",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[tam * tam];
            float inv = 2f / tam;
            for (int y = 0; y < tam; y++)
            {
                float ny = (y + 0.5f) * inv - 1f;
                int linha = y * tam;
                for (int x = 0; x < tam; x++)
                {
                    float nx = (x + 0.5f) * inv - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - r);
                    a *= a;
                    pixels[linha + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            texturaNuvemReserva = tex;
            return texturaNuvemReserva;
        }

        /// <summary>
        /// Textura 8×64 de degradê suave ao longo do comprimento (V = 0 base → 1 ponta)
        /// para o cone do farol desaparecer suavemente sem linha dura na saída nem na ponta.
        /// </summary>
        private static Texture2D ObterTexturaFeixeSuave()
        {
            if (texturaFeixeSuave != null) return texturaFeixeSuave;

            const int largura = 8;
            const int altura = 64;
            var tex = new Texture2D(largura, altura, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "M2_FeixeSuave",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[largura * altura];
            for (int y = 0; y < altura; y++)
            {
                float v = (y + 0.5f) / altura; // 0 = base na lâmpada, 1 = ponta distante
                float entrada = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.06f, v));
                float saida = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 1f, v));
                float alfa = entrada * saida * saida;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alfa) * 255f);
                var cor = new Color32(255, 255, 255, a);
                int linha = y * largura;
                for (int x = 0; x < largura; x++)
                    pixels[linha + x] = cor;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            texturaFeixeSuave = tex;
            return texturaFeixeSuave;
        }
    }
}
