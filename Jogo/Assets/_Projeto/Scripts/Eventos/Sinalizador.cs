using System;
using Jogo.Audio;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Pistola sinalizadora (E7, GDD 12.2): gasta 1 cartucho, solta um sinal brilhante que sobe com rastro
    /// e avisa o DiretorEncontros, que decide pela regra pura (RegraSinalizador) se o avião viu.
    /// O botão principal com a pistola na mão chama TentarDisparar (ligado junto com as armas da E6).
    /// </summary>
    public static class Sinalizador
    {
        public const string IdPistola = "pistola_sinalizadora";
        public const string IdCartucho = "cartucho";

        /// <summary>Um sinal foi disparado (origem e direção no mundo).</summary>
        public static event Action<Vector3, Vector3> Disparou;

        private static GameObject prefabSinal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Disparou = null;
            prefabSinal = null;
        }

        /// <summary>Gasta um cartucho e dispara. False se não há cartucho.</summary>
        public static bool TentarDisparar(Partida partida, Vector3 origem, Vector3 direcao)
        {
            if (partida == null || partida.Inventario.Quantidade(IdCartucho) <= 0)
            {
                if (partida != null) partida.Avisar(Textos.T("aviso.sem_cartucho"));
                return false;
            }
            partida.Inventario.Remover(IdCartucho, 1);
            Disparar(origem, direcao);
            return true;
        }

        public static void Disparar(Vector3 origem, Vector3 direcao)
        {
            if (direcao.sqrMagnitude < 1e-6f) direcao = Vector3.up;
            if (prefabSinal == null) prefabSinal = Resources.Load<GameObject>("Modelos/Ceu/SinalLuminoso");
            if (prefabSinal != null)
            {
                GameObject sinal = UnityEngine.Object.Instantiate(prefabSinal, origem, Quaternion.LookRotation(direcao));
                var voo = sinal.GetComponent<SinalLuminoso>();
                if (voo != null) voo.Lancar(direcao);
            }
            SistemaAudio.Tocar("sinalizador_tiro", origem);
            Disparou?.Invoke(origem, direcao);
        }
    }
}
