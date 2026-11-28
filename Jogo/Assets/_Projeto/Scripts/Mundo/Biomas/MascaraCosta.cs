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

        public const float AlturaMinima = -4f;
        public const float AlturaMaxima = 2f;

        /// <summary>Carrega a máscara do bioma (ou "comum"); null se a ilha ainda não tem.</summary>
        public static MascaraCosta Carregar(string id) =>
            string.IsNullOrEmpty(id) ? null : Resources.Load<MascaraCosta>("Biomas/Costa/" + id);
    }
}
