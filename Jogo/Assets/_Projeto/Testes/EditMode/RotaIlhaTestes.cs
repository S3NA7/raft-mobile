using System;
using Jogo.Core;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>FIX-02: o navio pirata nunca planeja passar pela ilha, contorna e não encosta o casco na costa.</summary>
    public class RotaIlhaTestes
    {
        private const float RaioCasco = 11f;
        private static readonly string[] Ilhas = { "comum", "savana", "caverna", "pirata", "vulcao" };

        private static ZonaIlha[] Uma(float x, float z, float costa) => new[] { new ZonaIlha(new Vector2(x, z), costa) };

        [Test]
        public void RetaCruza_SegmentoEPontas()
        {
            Assert.IsTrue(RotaIlha.RetaCruza(new Vector2(-50, 0), new Vector2(50, 0), Vector2.zero, 10f));
            Assert.IsTrue(RotaIlha.RetaCruza(new Vector2(-50, 9), new Vector2(50, 9), Vector2.zero, 10f));
            Assert.IsFalse(RotaIlha.RetaCruza(new Vector2(-50, 11), new Vector2(50, 11), Vector2.zero, 10f));
            Assert.IsFalse(RotaIlha.RetaCruza(new Vector2(20, 0), new Vector2(50, 0), Vector2.zero, 10f), "a ilha ficou para trás");
            Assert.IsTrue(RotaIlha.RetaCruza(new Vector2(3, 0), new Vector2(3, 0), Vector2.zero, 10f), "ponto parado dentro");
        }

        [Test]
        public void Entrada_SemIlha_UsaADirecaoPreferida()
        {
            Assert.IsTrue(RotaIlha.EscolherEntrada(new Vector2(5, 5), new Vector2(0, 2), 200f, new ZonaIlha[2], 0, out Vector2 entrada));
            Assert.AreEqual(new Vector2(5f, 205f), entrada);
        }

        [Test]
        public void Entrada_NuncaDentroNemAtravessandoIlha_EmQualquerDirecao()
        {
            foreach (float costa in new[] { 18.3f, 35.9f, 52.7f })
            for (int anguloIlha = 0; anguloIlha < 360; anguloIlha += 30)
            for (int distanciaIlha = (int)(costa + ZonaIlha.Margem) + 2; distanciaIlha < 260; distanciaIlha += 23)
            for (int preferida = 0; preferida < 360; preferida += 45)
            {
                Vector2 jangada = new Vector2(100f, -40f);
                Vector2 centro = jangada + Direcao(anguloIlha) * distanciaIlha;
                ZonaIlha[] zonas = Uma(centro.x, centro.y, costa);
                Assert.IsTrue(RotaIlha.EscolherEntrada(jangada, Direcao(preferida), 200f, zonas, 1, out Vector2 entrada),
                    $"costa {costa}, ilha a {distanciaIlha} m em {anguloIlha}°");
                Assert.IsFalse(RotaIlha.RetaCruza(entrada, jangada, centro, zonas[0].RaioExclusao));
                Assert.AreEqual(200f, (entrada - jangada).magnitude, 0.05f);
            }
        }

        [Test]
        public void Entrada_PertoDaIlha_PrefereOMarAbertoDoLadoOposto()
        {
            Assert.IsTrue(RotaIlha.EscolherEntrada(Vector2.zero, Vector2.up, 200f, Uma(0f, 120f, 30f), 1, out Vector2 entrada));
            Assert.AreEqual(0f, entrada.x, 0.01f);
            Assert.AreEqual(-200f, entrada.y, 0.01f);
        }

        [Test]
        public void Entrada_JangadaEncostadaNaIlha_AdiaEMostraOLadoDoMar()
        {
            ZonaIlha[] zonas = Uma(0f, 0f, 32f);
            Assert.IsFalse(RotaIlha.EscolherEntrada(new Vector2(40f, 0f), Vector2.left, 200f, zonas, 1, out Vector2 entrada));
            Assert.AreEqual(240f, entrada.x, 0.01f, "lado do mar aberto, para o navio do final");
            Assert.AreEqual(0f, entrada.y, 0.01f);
        }

        /// <summary>
        /// Navega como o NavioPirata (giro limitado por segundo e avanço para a frente) até a jangada, com a ilha no
        /// meio do caminho, e guarda a menor distância do centro da ilha.
        /// </summary>
        private static float Navegar(Vector2 inicio, Vector2 jangada, ZonaIlha[] zonas, int quantidade, float velocidade,
            float giroPorSegundo, float dt, float tempo, out float chegou, bool comTrava = true)
        {
            Vector2 posicao = inicio;
            Vector2 frente = (jangada - inicio).normalized;
            float menor = float.MaxValue;
            chegou = float.MaxValue;
            for (float t = 0f; t < tempo; t += dt)
            {
                Vector2 desejada = jangada - posicao;
                Vector2 direcao = RotaIlha.Desviar(posicao, desejada, jangada, zonas, quantidade, RaioCasco);
                float giro = Mathf.Clamp(Vector2.SignedAngle(frente, direcao), -giroPorSegundo * dt, giroPorSegundo * dt);
                frente = (Vector2)(Quaternion.Euler(0f, 0f, giro) * frente);
                posicao += frente * (velocidade * dt);
                if (comTrava) posicao = RotaIlha.Prender(posicao, zonas, quantidade, RaioCasco);
                for (int i = 0; i < quantidade; i++)
                    menor = Mathf.Min(menor, (posicao - zonas[i].centro).magnitude - zonas[i].raioCosta);
                chegou = Mathf.Min(chegou, (posicao - jangada).magnitude);
                if (chegou < 38f) break;
            }
            return menor;
        }

        [TestCase(18.3f)]
        [TestCase(32.1f)]
        [TestCase(37.9f)]
        [TestCase(52.7f)]
        public void IlhaNoCaminho_ContornaEChega_SemEncostarOCasco(float costa)
        {
            // Os giros e as velocidades cobrem os navios T1 e T2, e o dt cobre de 60 fps até um quadro ruim.
            foreach (float velocidade in new[] { 4f, 7f })
            foreach (float giro in new[] { 14f, 28f })
            foreach (float dt in new[] { 1f / 60f, 0.1f })
            foreach (float lateral in new[] { -20f, -0.5f, 0f, 0.5f, 20f })
            {
                ZonaIlha[] zonas = Uma(0f, 0f, costa);
                float longe = costa + ZonaIlha.Margem + 60f;
                float menor = Navegar(new Vector2(lateral, longe), new Vector2(0f, -longe), zonas, 1,
                    velocidade, giro, dt, 240f, out float chegou);
                string caso = $"costa {costa}, v {velocidade}, giro {giro}, dt {dt:0.000}, lateral {lateral}";
                Assert.GreaterOrEqual(menor, RaioCasco - 0.01f, "casco na costa: " + caso);
                Assert.Less(chegou, 38f, "não chegou ao alcance da jangada: " + caso);
            }
        }

        [Test]
        public void OContornoSozinho_JaMantemOCascoLonge_ATravaESoReserva()
        {
            ZonaIlha[] zonas = Uma(0f, 0f, 37.9f);
            float menor = Navegar(new Vector2(0.5f, 130f), new Vector2(0f, -130f), zonas, 1, 7f, 20f, 1f / 60f, 240f, out _, comTrava: false);
            Assert.Greater(menor, RaioCasco, $"o desvio deixou só {menor:0.0} m até a costa");
        }

        [Test]
        public void JangadaEncostadaNaPraia_NavioNaoPassaDaJangada()
        {
            ZonaIlha[] zonas = Uma(0f, 0f, 32.1f);
            var jangada = new Vector2(40f, 0f);
            float menor = Navegar(new Vector2(240f, 10f), jangada, zonas, 1, 7f, 20f, 1f / 60f, 120f, out float chegou);
            Assert.GreaterOrEqual(menor, RaioCasco - 0.01f);
            Assert.Less(chegou, 38f, "pelo mar aberto, ele ainda chega ao alcance dos canhões");
        }

        [Test]
        public void DuasIlhas_AsDuasSaoRespeitadas()
        {
            var zonas = new[] { new ZonaIlha(new Vector2(-70f, 0f), 18.3f), new ZonaIlha(new Vector2(60f, 40f), 37.9f) };
            float menor = Navegar(new Vector2(0f, 220f), new Vector2(0f, -160f), zonas, 2, 6f, 18f, 1f / 60f, 300f, out _);
            Assert.GreaterOrEqual(menor, RaioCasco - 0.01f);
        }

        [Test]
        public void Prender_TiraDeDentro_AteNoCentroExato()
        {
            ZonaIlha[] zonas = Uma(10f, 20f, 30f);
            foreach (Vector2 p in new[] { new Vector2(10f, 20f), new Vector2(11f, 20f), new Vector2(10f, -5f) })
                Assert.AreEqual(41f, (RotaIlha.Prender(p, zonas, 1, RaioCasco) - zonas[0].centro).magnitude, 0.001f);
            var fora = new Vector2(80f, 20f);
            Assert.AreEqual(fora, RotaIlha.Prender(fora, zonas, 1, RaioCasco));
        }

        [Test]
        public void LadoDoMar_SoPertoDaIlha()
        {
            Vector2 lado = Vector2.up;
            Assert.IsFalse(RotaIlha.LadoDoMar(new Vector2(200f, 0f), Uma(0f, 0f, 30f), 1, ref lado));
            Assert.AreEqual(Vector2.up, lado);
            Assert.IsTrue(RotaIlha.LadoDoMar(new Vector2(45f, 0f), Uma(0f, 0f, 30f), 1, ref lado));
            Assert.AreEqual(Vector2.right, lado);
        }

        [Test]
        public void ContasSemLixo()
        {
            ZonaIlha[] zonas = Uma(0f, 60f, 30f);
            Vector2 soma = Vector2.zero, lado = Vector2.up;
            for (int vez = 0; vez < 2; vez++)
            {
                long antes = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    soma += RotaIlha.Desviar(new Vector2(i, 0f), Vector2.up, new Vector2(0f, 200f), zonas, 1, RaioCasco);
                    soma += RotaIlha.Prender(new Vector2(i, 50f), zonas, 1, RaioCasco);
                    RotaIlha.LadoDoMar(soma, zonas, 1, ref lado);
                }
                long bytes = GC.GetAllocatedBytesForCurrentThread() - antes;
                if (vez == 1) Assert.AreEqual(0, bytes);
            }
            Assert.IsFalse(float.IsNaN(soma.x));
        }

        // ---------- O raio vem da costa de verdade ----------

        [Test]
        public void RaioDaCosta_BateComAMascara_EEMaiorQueOPraia([ValueSource(nameof(Ilhas))] string id)
        {
            MascaraCosta mascara = MascaraCosta.Carregar(id);
            Assert.IsNotNull(mascara, id);
            float medido = MascaraCosta.MedirRaioCosta(mascara.textura, mascara.meioLado);
            Assert.AreEqual(medido, mascara.raioCosta, 0.25f,
                $"{id}: a costa mudou (medido {medido:0.0} m); atualize o raioCosta de Resources/Biomas/Costa/{id}");
            var bioma = Resources.Load<BiomaDefinicao>("Biomas/" + id);
            if (bioma != null) Assert.Greater(mascara.raioCosta, bioma.raioPraia, id);
        }

        private static Vector2 Direcao(float graus) =>
            new Vector2(Mathf.Sin(graus * Mathf.Deg2Rad), Mathf.Cos(graus * Mathf.Deg2Rad));
    }
}
