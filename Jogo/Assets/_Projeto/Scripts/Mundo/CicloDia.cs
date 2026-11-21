using Jogo.Core;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Dia e noite: gira o sol, muda as cores do céu, da neblina e da luz ambiente.
    /// À noite a mesma luz vira um "luar" azulado e fraco, vindo do lado oposto.
    /// A hora fica no save (EstadoJogo.horaDoDia).
    /// </summary>
    public class CicloDia : MonoBehaviour
    {
        [SerializeField] private Light sol;
        [SerializeField] private Camera cameraPrincipal;

        private static readonly Color CeuDia = new Color(0.62f, 0.84f, 0.97f);
        private static readonly Color CeuTarde = new Color(0.98f, 0.66f, 0.45f);
        private static readonly Color CeuNoite = new Color(0.04f, 0.07f, 0.15f);
        private static readonly Color LuzDia = new Color(1f, 0.95f, 0.85f);
        private static readonly Color LuzTarde = new Color(1f, 0.6f, 0.35f);
        private static readonly Color LuzLua = new Color(0.55f, 0.65f, 1f);

        /// <summary>De noite (dá para dormir)?</summary>
        public static bool EhNoite(float hora) => hora < 0.22f || hora > 0.78f;

        private void Awake()
        {
            if (sol == null) sol = GetComponent<Light>();
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            if (cameraPrincipal == null) cameraPrincipal = Camera.main;

            EstadoJogo estado = partida.Estado;
            float duracao = Mathf.Max(1f, Balanceamento.Atual.duracaoDiaMinutos * 60f);
            estado.horaDoDia = Mathf.Repeat(estado.horaDoDia + Time.deltaTime / duracao, 1f);
            Aplicar(estado.horaDoDia);
        }

        private void Aplicar(float hora)
        {
            // Ângulo do sol: 0° no amanhecer (hora 0,25), 90° ao meio-dia, 180° no pôr do sol.
            float angulo = (hora - 0.25f) * 360f;
            float altura = Mathf.Sin(angulo * Mathf.Deg2Rad); // -1 (meia-noite) a 1 (meio-dia)

            float dia = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.3f, altura));
            float horizonte = Mathf.Clamp01(1f - Mathf.Abs(altura) / 0.3f) * (altura > -0.2f ? 1f : 0f);

            Color ceu = Color.Lerp(CeuNoite, CeuDia, dia);
            ceu = Color.Lerp(ceu, CeuTarde, horizonte * 0.55f);

            if (cameraPrincipal != null) cameraPrincipal.backgroundColor = ceu;
            RenderSettings.fogColor = ceu;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.12f, 0.15f, 0.28f), new Color(0.66f, 0.84f, 0.96f), dia);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.1f, 0.13f, 0.22f), new Color(0.55f, 0.74f, 0.82f), dia);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.05f, 0.07f, 0.12f), new Color(0.25f, 0.42f, 0.5f), dia);

            if (sol == null) return;
            if (altura >= 0f)
            {
                // Sol: some suavemente perto do horizonte, para a troca com a lua não "piscar".
                sol.transform.rotation = Quaternion.Euler(angulo, -35f, 0f);
                sol.color = Color.Lerp(LuzTarde, LuzDia, Mathf.InverseLerp(0f, 0.4f, altura));
                sol.intensity = 1.2f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.15f, altura));
            }
            else
            {
                // Lua: do lado oposto do céu, fraca e azulada.
                sol.transform.rotation = Quaternion.Euler(angulo - 180f, 145f, 0f);
                sol.color = LuzLua;
                sol.intensity = 0.35f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.15f, -altura));
            }
        }
    }
}
