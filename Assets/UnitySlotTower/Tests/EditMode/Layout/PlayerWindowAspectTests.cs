using NUnit.Framework;
using UnitySlotTower.Layout;

namespace UnitySlotTower.Tests.EditMode.Layout
{
    public sealed class PlayerWindowAspectTests
    {
        [TestCase(1080, 687, 916)]
        [TestCase(1440, 918, 1224)]
        [TestCase(2160, 960, 1280)]
        [TestCase(0, 960, 1280)]
        public void Size_FitsDisplayAtThreeByFour(int displayHeight, int width, int height)
        {
            var size = PlayerWindowAspect.Size(displayHeight);
            Assert.That(size, Is.EqualTo((width, height)));
            Assert.That(size.width * 4, Is.EqualTo(size.height * 3), "3:4");
        }
    }
}
