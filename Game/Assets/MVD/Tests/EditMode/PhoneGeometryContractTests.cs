// Add to the existing EditMode test assembly after checking for duplicate test names.
using System;
using NUnit.Framework;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Tests
{
    public sealed class RepairPhoneDataContractTests
    {
        RotaryPhoneData data;
        [SetUp] public void Create()
        {
            data = ScriptableObject.CreateInstance<RotaryPhoneData>();
            data.PuzzleId = "phone.1980";
            data.Symbols = new[] { "Aries", "Scorpius", "Libra", "Aquarius" };
            data.Indices = new[] { 1, 9, 8, 10 };
        }
        [TearDown] public void Destroy() => UnityEngine.Object.DestroyImmediate(data);
        [Test] public void TenRequiresTwoDigits()
        {
            Assert.That(data.DialNumber(), Is.EqualTo("19810"));
            Assert.That(data.DialNumber().Length, Is.EqualTo(5));
        }
        [TestCase(0)] [TestCase(11)] [TestCase(-1)]
        public void RejectsInvalidSymbolIndex(int value)
        {
            data.Indices[3] = value;
            Assert.Throws<InvalidOperationException>(() => data.DialNumber());
        }
        [Test] public void RejectsUnpairedSymbol() { data.Symbols = new[] { "Aries" }; Assert.Throws<InvalidOperationException>(() => data.DialNumber()); }
        [Test] public void RejectsMissingPuzzleId() { data.PuzzleId = ""; Assert.Throws<InvalidOperationException>(() => data.DialNumber()); }
    }
}
