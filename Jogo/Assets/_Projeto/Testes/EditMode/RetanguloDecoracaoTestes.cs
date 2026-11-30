using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// V1-02: a decoração ocupa um retângulo que gira com ela. Com o círculo antigo, uma estante de 25 cm de fundo
    /// ficava a uns 40 cm da parede.
    /// </summary>
    public class RetanguloDecoracaoTestes
    {
        private const string Estante = "estante"; // 1,00 × 0,25 m
        private const string Mesa = "mesa";       // 0,70 × 0,70 m
        private const string Barril = "barril";   // círculo de 0,275 m
        private const float Celula = MedidasJangada.Celula;

        private static MedidaDecoracao Medir(string tipo) =>
            tipo == Estante ? new MedidaDecoracao(0.5f, 0.125f, 0.98f)
            : tipo == Mesa ? new MedidaDecoracao(0.35f, 0.35f, 0.7f)
            : new MedidaDecoracao(0.275f, 0.56f);

        private static readonly Func<string, MedidaDecoracao> Medidas = Medir;

        private MapaConstrucao mapa;

        [SetUp]
        public void Montar()
        {
            var dados = new DadosJangada();
            for (int x = -3; x < 3; x++)
                for (int z = -3; z < 3; z++)
                    if (dados.Celula(x, z) == null) dados.celulas.Add(new CelulaJangada(x, z, "fundacao"));
            mapa = new MapaConstrucao(dados);
        }

        private MotivoConstrucao Pode(string tipo, float x, float z, float giro) =>
            LogicaDecoracao.Validar(mapa, Medidas, tipo, x, 0, z, giro);

        private void Por(string tipo, float x, float z, float giro) => mapa.Dados.decoracoes.Add(
            new DecoracaoLivre { id = mapa.Dados.NovoId(), tipo = tipo, x = x, z = z, giro = giro });

        [Test]
        public void EstanteDeCostas_FicaA6CentimetrosDaParede_EGiradaNaoCabeAli()
        {
            mapa.Adicionar(new LugarPeca(TiposPeca.Parede, 0, 0, 0, 0)); // na aresta z = 1,5, com 6 cm para cada lado
            float z = Celula - 0.25f; // o encaixe mais perto da parede
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 0.75f, z, 0f), "de costas para a parede");
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 0.75f, z, 180f), "de frente para a parede");
            Assert.AreEqual(MotivoConstrucao.SemEspaco, Pode(Estante, 0.75f, z, 90f), "girada, atravessaria a parede");
            Assert.AreEqual(MotivoConstrucao.SemEspaco, Pode(Estante, 0.75f, z, 45f));
            float folga = Celula - 0.06f - (z + 0.125f);
            TestContext.WriteLine($"estante até a parede: {folga * 100f:0.0} cm (com o círculo, {(0.515f - 0.125f) * 100f:0} cm)");
            Assert.LessOrEqual(folga, 0.07f);
        }

        [Test]
        public void DoisMoveis_CostasComCostasPode_SobrepostosOuCruzadosNao()
        {
            Por(Estante, 0.75f, 0f, 0f);
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 0.75f, 0.25f, 0f), "costas com costas, encostadas");
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 1.75f, 0f, 0f), "lado a lado, encostadas");
            Assert.AreEqual(MotivoConstrucao.Ocupado, Pode(Estante, 1.5f, 0f, 0f));
            Assert.AreEqual(MotivoConstrucao.Ocupado, Pode(Estante, 0.75f, 0.25f, 90f), "cruzada");
            Assert.AreEqual(MotivoConstrucao.Ocupado, Pode(Mesa, 0.75f, 0.25f, 0f));
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Mesa, 0.75f, 0.5f, 0f));
        }

        [Test]
        public void MovelERedondo_UsamAFormaDeCadaUm()
        {
            Por(Estante, 0f, 0f, 0f);
            Assert.AreEqual(MotivoConstrucao.Ocupado, Pode(Barril, 0f, 0.25f, 0f));
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Barril, 0f, 0.5f, 0f), "0,125 + 0,275 = 0,40 m");
            mapa.Dados.decoracoes.Clear();
            Por(Barril, 0f, 0f, 0f);
            Assert.AreEqual(MotivoConstrucao.Ocupado, Pode(Estante, 0f, 0.25f, 0f), "a ordem não muda a regra");
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 0f, 0.5f, 0f));
            Assert.AreEqual(MotivoConstrucao.Ocupado, Pode(Estante, 0f, 0.5f, 90f), "de ponta, alcança o barril");
        }

        [Test]
        public void PilarEBeirada_RespeitamOGiro()
        {
            mapa.Adicionar(new LugarPeca(TiposPeca.Pilar, 0, 0, 0, 2)); // no canto (1,5; 1,5)
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 0.75f, 1.5f, 0f), "a ponta para a 13 cm do eixo do pilar");
            Assert.AreEqual(MotivoConstrucao.SemEspaco, Pode(Estante, 1f, 1.5f, 0f));
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, 1.25f, 0.75f, 90f));

            float beirada = 3f * Celula;
            Assert.AreEqual(MotivoConstrucao.Pode, Pode(Estante, beirada - 0.25f, 0f, 90f), "ao longo da beirada");
            Assert.AreEqual(MotivoConstrucao.SemPiso, Pode(Estante, beirada - 0.25f, 0f, 0f), "de ponta, sobra para fora");
        }

        [Test]
        public void Mirar_AcertaACaixaGirada_ENaoOVazioAoLado()
        {
            Por(Estante, 0f, 0f, 0f);
            Vector3 frente = Vector3.forward;
            Assert.IsTrue(LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(0.45f, 0.5f, -2f), frente, 5f, out int id, out float distancia));
            Assert.AreEqual(mapa.Dados.decoracoes[0].id, id);
            Assert.AreEqual(2f - 0.125f, distancia, 0.001f);
            // 30 cm atrás do centro: dentro do círculo antigo (0,515 m), fora da estante.
            Assert.IsFalse(LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(-2f, 0.5f, 0.3f), Vector3.right, 5f, out _, out _));
            mapa.Dados.decoracoes[0].giro = 90f;
            Assert.IsTrue(LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(-2f, 0.5f, 0.3f), Vector3.right, 5f, out _, out distancia));
            Assert.AreEqual(2f - 0.125f, distancia, 0.001f);
            Assert.IsFalse(LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(0.45f, 0.5f, -2f), frente, 5f, out _, out _));
        }

        /// <summary>Compara a regra com outra conta: recortar o retângulo girado pela célula e medir a área que sobra.</summary>
        [Test]
        public void MilharesDePosicoesEGiros_BatemComUmaContaIndependente()
        {
            var acaso = new System.Random(20261130);
            int dentro = 0, fora = 0;
            for (int i = 0; i < 20000; i++)
            {
                mapa.Dados.decoracoes.Clear();
                float x = (float)(acaso.NextDouble() * 6d - 3d), z = (float)(acaso.NextDouble() * 6d - 3d);
                float giro = (float)(acaso.NextDouble() * 720d - 360d);
                string tipo = acaso.Next(2) == 0 ? Estante : Mesa;
                Por(tipo, x, z, giro);
                int gx = acaso.Next(-3, 3), gz = acaso.Next(-3, 3);
                MedidaDecoracao m = Medir(tipo);
                const float folga = 0.01f; // a mesma da regra: encostar não conta
                float area = AreaNaCelula(x, z, giro, m.meiaLargura - folga, m.meioFundo - folga, gx, gz);
                if (area > 0f && area < 1e-5f) continue; // no limite, o arredondamento decide
                bool regra = LogicaDecoracao.OcupaCelula(mapa, Medidas, gx, 0, gz);
                Assert.AreEqual(area > 0f, regra, $"{tipo} em ({x}; {z}), giro {giro}, célula ({gx}; {gz}), área {area}");
                if (regra) dentro++; else fora++;
            }
            TestContext.WriteLine($"conta independente: {dentro} casos ocupando e {fora} livres, todos iguais à regra");
            Assert.Greater(dentro, 500, "o teste precisa ter muitos casos dos dois tipos");
            Assert.Greater(fora, 500);
        }

        private static float AreaNaCelula(float x, float z, float giro, float meiaX, float meiaZ, int gx, int gz)
        {
            Quaternion rotacao = Quaternion.Euler(0f, giro, 0f); // a mesma rotação que o modelo recebe no jogo
            var poligono = new List<Vector2>();
            foreach (Vector2 canto in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) })
            {
                Vector3 p = rotacao * new Vector3(canto.x * meiaX, 0f, canto.y * meiaZ);
                poligono.Add(new Vector2(x + p.x, z + p.z));
            }
            poligono = Recortar(poligono, p => p.x - gx * Celula);
            poligono = Recortar(poligono, p => (gx + 1) * Celula - p.x);
            poligono = Recortar(poligono, p => p.y - gz * Celula);
            poligono = Recortar(poligono, p => (gz + 1) * Celula - p.y);
            float area = 0f;
            for (int i = 0; i < poligono.Count; i++)
            {
                Vector2 a = poligono[i], b = poligono[(i + 1) % poligono.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return Mathf.Abs(area) * 0.5f;
        }

        private static List<Vector2> Recortar(List<Vector2> poligono, Func<Vector2, float> distancia)
        {
            var saida = new List<Vector2>();
            for (int i = 0; i < poligono.Count; i++)
            {
                Vector2 a = poligono[i], b = poligono[(i + 1) % poligono.Count];
                float da = distancia(a), db = distancia(b);
                if (da >= 0f) saida.Add(a);
                if (da >= 0f != db >= 0f) saida.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return saida;
        }

        [Test]
        public void ValidarEMirarComRetangulos_NaoCriamLixo()
        {
            for (int i = 0; i < 20; i++) Por(i % 2 == 0 ? Estante : Barril, -4f + i * 0.4f, -3f, i * 15f);
            void Consultar()
            {
                for (int i = 0; i < 500; i++)
                {
                    LogicaDecoracao.Validar(mapa, Medidas, Estante, 0f, 0, 1f, i * 15f);
                    LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(0f, 1f, 2f), Vector3.back, 6f, out _, out _);
                }
            }
            ContadorLixo.Alocacoes(Consultar); // aquece
            Assert.AreEqual(0, ContadorLixo.Alocacoes(Consultar));
        }
    }
}
