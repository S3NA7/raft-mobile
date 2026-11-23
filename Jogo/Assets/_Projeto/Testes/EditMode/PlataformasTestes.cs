using Jogo.Core;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Plataformas e flutuação (E9, GDD 0.4).</summary>
    public class PlataformasTestes
    {
        private GameObject a, b;

        [TearDown]
        public void Limpar()
        {
            foreach (GameObject g in new[] { a, b })
            {
                if (g == null) continue;
                var p = g.GetComponent<PlataformaNavio>();
                if (p != null) RegistroPlataformas.Remover(p);
                Object.DestroyImmediate(g);
            }
            a = b = null;
        }

        private static PlataformaNavio Barco(string nome, Vector3 posicao, float rumo, out GameObject raiz, float alturaConves = 1.2f,
            Vector3? tamanho = null, Vector3? centro = null)
        {
            raiz = new GameObject(nome);
            raiz.transform.SetPositionAndRotation(posicao, Quaternion.Euler(0f, rumo, 0f));
            var piso = new GameObject("Conves");
            piso.transform.SetParent(raiz.transform, false);
            var caixa = piso.AddComponent<BoxCollider>();
            Vector3 t = tamanho ?? new Vector3(4f, 0.4f, 8f);
            caixa.size = t;
            caixa.center = centro ?? new Vector3(0f, alturaConves - t.y * 0.5f, 0f);
            caixa.enabled = false; // só a forma conta
            var plataforma = raiz.AddComponent<PlataformaNavio>();
            plataforma.Configurar(new[] { caixa }, new BoxCollider[0], new Transform[0]);
            return plataforma;
        }

        [Test]
        public void Navio_PisoPelaTampaDaCaixa_EmCoordenadasLocais()
        {
            PlataformaNavio p = Barco("Navio", new Vector3(10f, 0.5f, 5f), 30f, out a);
            Assert.IsTrue(p.PisoEm(new Vector3(1f, 1.3f, 2f), out float piso));
            Assert.AreEqual(1.2f, piso, 1e-3f);
            Assert.IsFalse(p.PisoEm(new Vector3(3f, 1.3f, 0f), out _), "fora da caixa em X: sem piso (borda do convés)");
            Assert.IsFalse(p.PisoEm(new Vector3(0f, 1.3f, 4.5f), out _), "fora da caixa em Z");
        }

        [Test]
        public void Navio_PisoAcimaDeUmDegrau_NaoConta_EBloqueiaOPasso()
        {
            PlataformaNavio p = Barco("Navio", Vector3.zero, 0f, out a);
            // Segundo piso (tombadilho) 1,5 m mais alto, na popa.
            var alto = new GameObject("Tombadilho");
            alto.transform.SetParent(a.transform, false);
            var caixa = alto.AddComponent<BoxCollider>();
            caixa.size = new Vector3(4f, 0.4f, 2f);
            caixa.center = new Vector3(0f, 2.5f, -3f);
            caixa.enabled = false;
            BoxCollider conves = a.transform.Find("Conves").GetComponent<BoxCollider>();
            p.Configurar(new[] { conves, caixa }, new BoxCollider[0], new Transform[0]);

            Assert.IsTrue(p.PisoEm(new Vector3(0f, 1.2f, -3f), out float piso));
            Assert.AreEqual(1.2f, piso, 1e-3f, "o tombadilho está acima de um degrau: o piso é o convés");
            Assert.IsTrue(p.Bloqueia(new Vector3(0f, 1.2f, -1.7f), new Vector3(0f, 0f, -0.1f)), "não sobe 1,5 m andando");
            Assert.IsFalse(p.Bloqueia(new Vector3(0f, 1.2f, 1f), new Vector3(0f, 0f, 0.1f)), "no plano anda livre");
        }

        [Test]
        public void Navio_AmuradaBloqueiaOPasso()
        {
            PlataformaNavio p = Barco("Navio", Vector3.zero, 0f, out a);
            var amurada = new GameObject("Amurada");
            amurada.transform.SetParent(a.transform, false);
            var caixa = amurada.AddComponent<BoxCollider>();
            caixa.size = new Vector3(0.2f, 0.9f, 8f);
            caixa.center = new Vector3(1.9f, 1.65f, 0f);
            caixa.enabled = false;
            p.Configurar(new[] { a.transform.Find("Conves").GetComponent<BoxCollider>() }, new[] { caixa }, new Transform[0]);
            Assert.IsTrue(p.Bloqueia(new Vector3(1.5f, 1.2f, 0f), new Vector3(0.1f, 0f, 0f)));
            Assert.IsFalse(p.Bloqueia(new Vector3(1.5f, 1.2f, 0f), new Vector3(-0.1f, 0f, 0f)));
        }

        [Test]
        public void Navio_RampaInclinada_PisoNaMesmaVertical_QualquerAlturaDaConsulta()
        {
            PlataformaNavio p = Barco("Navio", new Vector3(3f, 0.2f, -2f), 25f, out a);
            var rampaObj = new GameObject("Rampa");
            rampaObj.transform.SetParent(a.transform, false);
            rampaObj.transform.localPosition = new Vector3(0f, 2.0f, -3.55f);
            rampaObj.transform.localRotation = Quaternion.Euler(42f, 0f, 0f);
            var rampa = rampaObj.AddComponent<BoxCollider>();
            rampa.size = new Vector3(0.8f, 0.2f, 1.55f);
            rampa.enabled = false;
            p.Configurar(new[] { rampa }, new BoxCollider[0], new Transform[0]);

            // Altura esperada da tampa no z = -3,55 (centro): 2,0 + 0,1/cos(42°).
            float esperado = 2.0f + 0.1f / Mathf.Cos(42f * Mathf.Deg2Rad);
            Assert.IsTrue(p.PisoEm(new Vector3(0f, esperado, -3.55f), out float naTampa));
            Assert.AreEqual(esperado, naTampa, 0.01f);
            // Consultando 40 cm acima ou abaixo da tampa o piso tem de ser o MESMO (antes errava ~20 cm).
            Assert.IsTrue(p.PisoEm(new Vector3(0f, esperado - 0.4f, -3.55f), out float abaixo));
            Assert.AreEqual(esperado, abaixo, 0.01f);
            Assert.IsTrue(p.PisoEm(new Vector3(0f, esperado + 0.3f, -3.55f), out float acima));
            Assert.AreEqual(esperado, acima, 0.01f);
        }

        [Test]
        public void Navio_BordaSemAmurada_NaoDeixaCairAndando_MasPulandoSim()
        {
            PlataformaNavio p = Barco("Navio", Vector3.zero, 0f, out a); // convés x ±2, topo 1,2, sem paredes
            Assert.IsTrue(p.Bloqueia(new Vector3(1.6f, 1.2f, 0f), new Vector3(0.2f, 0f, 0f)), "andando para fora do piso: bloqueia");
            Assert.IsFalse(p.Bloqueia(new Vector3(1.6f, 2.3f, 0f), new Vector3(0.2f, 0f, 0f)), "pulando alto: passa por cima da borda");
            Assert.IsFalse(p.Bloqueia(new Vector3(0f, 1.2f, 0f), new Vector3(0.2f, 0f, 0f)), "no meio anda livre");
        }

        [Test]
        public void Escolher_TrocaDePlataforma_PreservaAPosicaoNoMundo()
        {
            PlataformaNavio navio = Barco("Navio", new Vector3(0f, 0f, 0f), 20f, out a);
            // "Prancha" de outro barco encostada, piso na mesma altura, sobrepondo a borda do navio.
            PlataformaNavio outro = Barco("Outro", new Vector3(3.2f, 0.1f, 0.4f), -15f, out b, 1.1f);
            RegistroPlataformas.Registrar(navio);
            RegistroPlataformas.Registrar(outro);

            Vector3 pes = navio.Referencia.TransformPoint(new Vector3(1.9f, 1.2f, 0f));
            Assert.IsTrue(RegistroPlataformas.Escolher(pes, null, out IPlataforma primeira, out Vector3 local1));
            Assert.IsTrue(RegistroPlataformas.Escolher(pes, primeira, out IPlataforma segunda, out Vector3 local2), "a outra também tem piso ali");
            Assert.AreNotSame(primeira, segunda);

            // A troca não teleporta: o mesmo ponto no mundo (o y só sobe até o piso, se estava abaixo).
            Vector3 mundo1 = primeira.Referencia.TransformPoint(local1);
            Vector3 mundo2 = segunda.Referencia.TransformPoint(local2);
            Assert.Less(new Vector2(mundo1.x - mundo2.x, mundo1.z - mundo2.z).magnitude, 0.05f);
            Assert.Less(Mathf.Abs(mundo1.y - mundo2.y), RegistroPlataformas.ToleranciaAcima + RegistroPlataformas.ToleranciaAbaixo);
        }

        [Test]
        public void Escolher_PesLongeDoPiso_NaoEntra()
        {
            PlataformaNavio navio = Barco("Navio", Vector3.zero, 0f, out a);
            RegistroPlataformas.Registrar(navio);
            Assert.IsFalse(RegistroPlataformas.Escolher(new Vector3(0f, 3f, 0f), null, out _, out _), "pulando alto: ainda não pisou");
            Assert.IsFalse(RegistroPlataformas.Escolher(new Vector3(0f, -0.5f, 0f), null, out _, out _), "nadando embaixo do casco");
            Assert.IsTrue(RegistroPlataformas.Escolher(new Vector3(0f, 1.3f, 0f), null, out _, out Vector3 local));
            Assert.AreEqual(1.3f, local.y, 1e-3f);
        }

        [Test]
        public void Flutuacao_AguaPlana_ReparteAltura_EInclinaPeloLado()
        {
            ResultadoFlutuacao plano = CalculoFlutuacao.Calcular(1f, 1f, 1f, 1f, 1f, 2f, 6f, 0.08f, 0.6f, 8f);
            Assert.AreEqual(1.08f, plano.altura, 1e-4f);
            Assert.AreEqual(0f, plano.inclinacaoX, 1e-4f);
            Assert.AreEqual(0f, plano.inclinacaoZ, 1e-4f);

            // Peso 2 no centro.
            ResultadoFlutuacao centroAlto = CalculoFlutuacao.Calcular(3f, 0f, 0f, 0f, 0f, 2f, 6f, 0f, 0.6f, 8f);
            Assert.AreEqual(1f, centroAlto.altura, 1e-4f);

            // Frente mais alta abaixa a proa no Unity (+X), direita mais alta levanta (+Z); limitado.
            ResultadoFlutuacao torto = CalculoFlutuacao.Calcular(0f, 5f, -5f, 5f, -5f, 1f, 1f, 0f, 1f, 8f);
            Assert.AreEqual(-8f, torto.inclinacaoX, 1e-4f);
            Assert.AreEqual(8f, torto.inclinacaoZ, 1e-4f);
        }

        [Test]
        public void Flutuacao_Amortecimento_NaoDependeDaTaxaDeQuadros()
        {
            Assert.AreEqual(1f, CalculoFlutuacao.Fator(3f, 0.016f, true));
            // 2 quadros de 1/60 ≈ 1 quadro de 1/30.
            float dois = 1f - (1f - CalculoFlutuacao.Fator(3f, 1f / 60f, false)) * (1f - CalculoFlutuacao.Fator(3f, 1f / 60f, false));
            Assert.AreEqual(CalculoFlutuacao.Fator(3f, 1f / 30f, false), dois, 1e-5f);
        }
    }
}
