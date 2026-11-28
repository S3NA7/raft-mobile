using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>Consultas sem alocação; obstáculos têm prioridade sobre alvos atrás deles.</summary>
    public sealed class MiraAssistida
    {
        private readonly RaycastHit[] acertos = new RaycastHit[128];
        public bool PrimeiroAcerto(Vector3 origem, Vector3 fim, Transform ignorar, out AlvoCombate alvo, out Vector3 ponto)
        {
            alvo = null; ponto = fim;
            Vector3 delta = fim - origem;
            float distancia = delta.magnitude;
            if (distancia < 0.00001f) return false;
            int total = Physics.RaycastNonAlloc(origem, delta / distancia, acertos, distancia, ~0, QueryTriggerInteraction.Ignore);
            // Buffer cheio: não deixa o tiro atravessar uma parede por falta de espaço na consulta.
            if (total == acertos.Length) { ponto = origem; return true; }
            float menor = distancia;
            bool encontrou = false;
            for (int i = 0; i < total; i++)
            {
                var hit = acertos[i];
                if (ignorar != null && hit.collider.transform.IsChildOf(ignorar)) continue;
                if (hit.distance > menor) continue;
                menor = hit.distance; ponto = hit.point; encontrou = true;
                AlvoCombate.Tentar(hit.collider, out alvo);
            }
            // O tubarão atual não tem colisor físico: usa esfera de acerto registrada pela Vida.
            var todos = AlvoCombate.Todos;
            for (int i = 0; i < todos.Count; i++)
            {
                var a = todos[i];
                if (!a.Valido || !a.SemColisor || (ignorar != null && a.transform.IsChildOf(ignorar))) continue;
                if (!BalisticaCombate.SegmentoAcertaEsfera(origem, fim, a.Centro, a.Raio, out float t, out Vector3 p) || t * distancia > menor) continue;
                menor = t * distancia; ponto = p; alvo = a; encontrou = true;
            }
            return encontrou;
        }
        public bool Visivel(Vector3 origem, AlvoCombate alvo, Transform ignorar) =>
            !PrimeiroAcerto(origem, alvo.Centro, ignorar, out var atingido, out _) || atingido == alvo;

        public AlvoCombate Escolher(Vector3 origem, Vector3 direcao, float alcance, float cone, Faccao origemFaccao, Transform ignorar, bool corpoACorpo)
        {
            AlvoCombate melhor = null;
            float menor = float.MaxValue;
            float menorAngulo = float.MaxValue;
            TipoAlvoMira melhorTipo = TipoAlvoMira.Comum;
            var config = ConfiguracaoCombate.Atual;
            float coneCentral = cone * (config != null ? Mathf.Clamp01(config.fracaoConeCentral) : 0.5f);
            var todos = AlvoCombate.Todos;
            for (int i = 0; i < todos.Count; i++)
            {
                var a = todos[i];
                if (!a.DisponivelParaMira || Aliancas.Aliados(origemFaccao, a.Receptor.Faccao)) continue;
                float raio = corpoACorpo ? 0f : a.Raio;
                if (!LogicaMiraAssistida.AlvoNoConeCorpoACorpo(origem, direcao, a.Centro, raio, alcance, cone, out float d, out float angulo)) continue;
                if (!corpoACorpo && angulo > cone) continue;
                TipoAlvoMira tipo = a.TipoMira;
                bool prefere = corpoACorpo ? d < menor : LogicaMiraAssistida.CandidatoMelhor(
                    d, angulo, tipo, menor, menorAngulo, melhorTipo, coneCentral);
                if (!prefere || !Visivel(origem, a, ignorar)) continue;
                menor = d; menorAngulo = angulo; melhorTipo = tipo; melhor = a;
            }
            return melhor;
        }
        public Vector3 Corrigir(Vector3 origem, Vector3 direcao, ArmaDefinicao arma, Transform ignorar, float multiplicador, float velocidade = 0f)
        {
            var alvo = Escolher(origem, direcao, arma.alcance, arma.coneMira, Faccao.Jogador, ignorar, false);
            if (alvo == null) return direcao.normalized;
            Vector3 assistida = LogicaMiraAssistida.CalcularDirecaoAssistida(origem, direcao, alvo.Centro, arma.coneMira, arma.forcaMira * multiplicador);
            // Projéteis: com o alvo travado, a mira já compensa a queda (no celular não dá para "mirar acima").
            return velocidade > 0f && arma.forcaMira * multiplicador > 0f
                ? LogicaMiraAssistida.CompensarQueda(origem, assistida, alvo.Centro, velocidade, arma.gravidade)
                : assistida;
        }
    }
}
