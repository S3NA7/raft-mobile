using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Lê do Android o estado de aquecimento e a temperatura da bateria.
    /// Fora do celular (editor) devolve "sem dado". Cada leitura passa pelo Java (JNI) e cria
    /// um pouco de lixo de memória: chame de tempos em tempos (segundos), nunca a cada quadro.
    /// </summary>
    public static class SensoresAndroid
    {
        public const int SemDado = -1;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject atividade;
        private static AndroidJavaObject gerenciadorEnergia;
        private static bool falhouEnergia;
        private static bool falhouBateria;

        private static AndroidJavaObject Atividade()
        {
            if (atividade == null)
            {
                using (var jogador = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    atividade = jogador.GetStatic<AndroidJavaObject>("currentActivity");
                }
            }
            return atividade;
        }

        private static AndroidJavaObject Energia()
        {
            if (gerenciadorEnergia == null && !falhouEnergia)
            {
                try { gerenciadorEnergia = Atividade().Call<AndroidJavaObject>("getSystemService", "power"); }
                catch (System.Exception erro) { falhouEnergia = true; Debug.LogWarning("[Desempenho] Sem PowerManager: " + erro.Message); }
            }
            return gerenciadorEnergia;
        }
#endif

        /// <summary>
        /// Estado de aquecimento do Android (0 normal, 1 leve, 2 moderado, 3 forte, 4 crítico,
        /// 5 emergência, 6 desligando) ou <see cref="SemDado"/>.
        /// </summary>
        public static int EstadoTermico()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJavaObject energia = Energia();
            if (energia == null) return SemDado;
            try { return energia.Call<int>("getCurrentThermalStatus"); } // Android 10 ou mais novo
            catch (System.Exception) { return SemDado; }
#else
            return SemDado;
#endif
        }

        /// <summary>
        /// Folga térmica prevista para daqui a 10 s: 0 = frio, 1 = vai começar a reduzir o
        /// desempenho. Devolve <see cref="SemDado"/> se o aparelho não informar.
        /// </summary>
        public static float FolgaTermica()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJavaObject energia = Energia();
            if (energia == null) return SemDado;
            try
            {
                float folga = energia.Call<float>("getThermalHeadroom", 10); // Android 11 ou mais novo
                return float.IsNaN(folga) ? SemDado : folga;
            }
            catch (System.Exception) { return SemDado; }
#else
            return SemDado;
#endif
        }

        /// <summary>Temperatura da bateria em °C, ou <see cref="SemDado"/>.</summary>
        public static float TemperaturaBateria()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (falhouBateria) return SemDado;
            try
            {
                using (var filtro = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED"))
                using (AndroidJavaObject estado = Atividade().Call<AndroidJavaObject>("registerReceiver", null, filtro))
                {
                    if (estado == null) return SemDado;
                    int decimos = estado.Call<int>("getIntExtra", "temperature", int.MinValue);
                    return decimos == int.MinValue ? SemDado : decimos / 10f;
                }
            }
            catch (System.Exception erro)
            {
                falhouBateria = true; // não tenta de novo a cada leitura
                Debug.LogWarning("[Desempenho] Sem temperatura da bateria: " + erro.Message);
                return SemDado;
            }
#else
            return SemDado;
#endif
        }

        /// <summary>Nome em português do estado de aquecimento.</summary>
        public static string NomeEstadoTermico(int estado)
        {
            switch (estado)
            {
                case 0: return "normal";
                case 1: return "leve";
                case 2: return "moderado";
                case 3: return "forte";
                case 4: return "crítico";
                case 5: return "emergência";
                case 6: return "desligando";
                default: return "?";
            }
        }
    }
}
