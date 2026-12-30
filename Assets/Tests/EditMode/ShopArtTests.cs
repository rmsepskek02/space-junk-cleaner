using System;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>상점 상품 그림. 그림 이름과 순서가 맞고, 편의·패키지 탭에 그림 없는 상품이 없는지 본다.</summary>
    public sealed class ShopArtTests
    {
        [Test]
        public void EveryPictureIsConnectedInOrder()
        {
            foreach (ShopPicture picture in Enum.GetValues(typeof(ShopPicture)))
            {
                Sprite sprite = ShopArt.Picture(picture);
                if (picture == ShopPicture.None)
                    Assert.IsNull(sprite);
                else
                    Assert.AreEqual($"Shop_{picture}_01", sprite ? sprite.name : null);
            }
        }

        [Test]
        public void EveryPlainOfferHasPicture()
        {
            foreach (ShopTab tab in new[] { ShopTab.Convenience, ShopTab.Packages })
                foreach (ShopOffer offer in CleanupShop.Offers(tab))
                    Assert.AreNotEqual(ShopPicture.None, offer.Picture, offer.Name);
        }
    }
}
