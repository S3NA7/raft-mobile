using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Máscara da costa de uma ilha (M1-05): assada na montagem do terreno (Antigravity, GerarTerreno*) e lida pelo
    /// mar (Oceano.shader) por 1 leitura de textura, para a água rasa e a espuma seguirem o contorno REAL da praia.
    ///
    /// CONTRATO (Claude ↔ Antigravity):
    /// - asset em Resources/Biomas/Costa/&lt;id&gt; (id do BiomaDefinicao; a ilha comum usa "comum");
    /// - <see cref="textura"/>: 128×128, R8, linear, clamp, bilinear, sem mipmaps, sub-asset deste asset;
    /// - cobre o quadrado centrado na ORIGEM da ilha (raiz da cena aditiva / transform da Ilha) com meio-lado
    ///   <see cref="meioLado"/> m; u = (x − cx + meioLado) / (2·meioLado), v = (z − cz + meioLado) / (2·meioLado);
    /// - valor = altura do terreno em y de −4 a +2 m mapeada para 0..1 (o nível do mar, y = 0, fica em 4/6 ≈ 0,667);
    ///   fora do terreno (mar aberto) = 0.
    /// - Globais enviados pelo AguaGlobais: _MascaraIlhaTex e _MascaraIlhaBounds = (cx, cz, 1/(2·meioLado), 1 se ativa).
    /// </summary>
    [CreateAssetMenu(menuName = "Jogo/Mundo/Máscara da costa", fileName = "costa")]
    public class MascaraCosta : ScriptableObject
    {
        public Texture2D textura;
        [Min(1f)] public float meioLado = 60f;
        [Tooltip("FIX-02: até onde vai a água rasa (menos de 1,5 m), em metros. Medido na textura ao assar.")]
        [Min(0f)] public float raioCosta;

        public const float AlturaMinima = -4f;
        public const float AlturaMaxima = 2f;

        /// <summary>Água mais rasa que isto conta como costa para os navios.</summary>
        public const float ProfundidadeNavio = 1.5f;

        /// <summary>Distância do centro até o ponto mais longe com terra ou água rasa (textura R8 do contrato acima).</summary>
        public static float MedirRaioCosta(Texture2D textura, float meioLado)
        {
            if (textura == null) return 0f;
            var dados = textura.GetPixelData<byte>(0);
            float limite = (-ProfundidadeNavio - AlturaMinima) / (AlturaMaxima - AlturaMinima) * 255f;
            int largura = textura.width, altura = textura.height;
            float maior = 0f;
            for (int j = 0; j < altura; j++)
            for (int i = 0; i < largura; i++)
            {
                if (dados[j * largura + i] < limite) continue;
                float x = ((i + 0.5f) / largura * 2f - 1f) * meioLado, z = ((j + 0.5f) / altura * 2f - 1f) * meioLado;
                maior = Mathf.Max(maior, x * x + z * z);
            }
            return Mathf.Sqrt(maior);
        }

        /// <summary>Carrega a máscara do bioma (ou "comum"); null se a ilha ainda não tem.</summary>
        public static MascaraCosta Carregar(string id) =>
            string.IsNullOrEmpty(id) ? null : Resources.Load<MascaraCosta>("Biomas/Costa/" + id);
    }
}
