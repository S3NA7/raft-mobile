using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>Ajustes do A8. Pode receber um asset; o padrão é criado uma única vez ao iniciar.</summary>
    [CreateAssetMenu(menuName = "Jogo/Ambiente submerso")]
    public sealed class ConfiguracaoAmbienteSubmerso : ScriptableObject
    {
        [Range(2f, 3f)] public float duracaoGotas = 2.5f;
        [Min(0.05f)] public float profundidadeConfirmarMergulho = 0.18f;
        [Min(0.05f)] public float tempoConfirmarMergulho = 0.25f;
        [Range(8, 64)] public int maximoParticulasAlto = 48;
        [Range(1f, 12f)] public float particulasPorSegundo = 8f;
        [Range(4f, 12f)] public float comprimentoFeixes = 8f;
        [Range(0.01f, 0.15f)] public float intensidadeFeixes = 0.055f;
    }
}
