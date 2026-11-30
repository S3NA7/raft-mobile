using System.Collections.Generic;
using Jogo.Ferramentas;
using Jogo.Itens;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// O celular usa os arquivos de Resources/Itens, criados antes do APK. Sem o arquivo, o editor usa o item do código:
    /// foi assim que o alforje funcionava nos testes e perdia o efeito no APK (30/11/2026).
    /// </summary>
    public class AssetsDosItensTestes
    {
        [Test]
        public void NenhumItemTemEfeitoVazio()
        {
            Assert.IsNull(PrepararItensE1b.ItemComEfeitoVazio(), "este item não faria nada no celular");
        }

        [Test]
        public void TodoItemDoCodigoTemArquivo_ComOsMesmosEfeitos()
        {
            List<ItemDefinicao> padroes = BancoItens.CriarItensPadrao();
            try
            {
                Assert.Greater(padroes.Count, 0);
                foreach (ItemDefinicao padrao in padroes)
                {
                    var arquivo = Resources.Load<ItemDefinicao>("Itens/" + padrao.id);
                    Assert.IsNotNull(arquivo, padrao.id + ": falta o arquivo (rode Jogo > Preparar itens e âncora)");
                    if (padrao.versaoDados < 2) continue; // formato antigo: os efeitos dele nascem na migração
                    int esperados = padrao.efeitos != null ? padrao.efeitos.Length : 0;
                    Assert.AreEqual(esperados, arquivo.efeitos != null ? arquivo.efeitos.Length : 0, padrao.id);
                    for (int i = 0; i < esperados; i++)
                    {
                        Assert.IsNotNull(arquivo.efeitos[i], padrao.id);
                        Assert.AreEqual(padrao.efeitos[i].GetType(), arquivo.efeitos[i].GetType(), padrao.id);
                        Assert.AreEqual(JsonUtility.ToJson(padrao.efeitos[i]), JsonUtility.ToJson(arquivo.efeitos[i]), padrao.id + ": valores");
                    }
                }
            }
            finally
            {
                foreach (ItemDefinicao padrao in padroes) Object.DestroyImmediate(padrao);
            }
        }

        [Test]
        public void Alforje_DoArquivo_AumentaAMochila()
        {
            var alforje = Resources.Load<ItemDefinicao>("Itens/alforje");
            Assert.IsNotNull(alforje);
            Assert.AreEqual(1, alforje.efeitos.Length);
            Assert.IsInstanceOf<EfeitoAmpliarMochila>(alforje.efeitos[0]);
        }
    }
}
