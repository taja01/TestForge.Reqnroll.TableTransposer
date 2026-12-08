using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VSTableTransformExtension.Tests
{
    [TestClass]
    public sealed class TableTransformerTests
    {
        [TestMethod]
        public void HorizontalTableSortsPropertiesAndPreservesDuplicatesEscapesAndNewline()
        {
            var input = "| z | a | a |\r\n    | one\\|two | two | three |\r\n";
            var success = TableTransformer.TryTransform(input, "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("| property | value |\r\n    | a | two |\r\n    | a | three |\r\n    | z | one\\|two |\r\n", result);
        }

        [TestMethod]
        public void VerticalTablePreservesOrderAndDuplicates()
        {
            var input = "  | property | value |\n  | z | first |\n  | a | middle |\n  | z | second |";
            var success = TableTransformer.TryTransform(input, "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("  | z | a | z |\n  | first | middle | second |", result);
        }

        [TestMethod]
        public void TwoByTwoWithConfiguredFirstHeaderIsVertical()
        {
            var success = TableTransformer.TryTransform("| FIELD | value |\n| name | Ada |", "field", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("| name |\n| Ada |", result);
        }

        [TestMethod]
        public void TwoByTwoWithoutConfiguredFirstHeaderIsHorizontalEvenWithTrailingNewline()
        {
            var success = TableTransformer.TryTransform("| name | age |\n| Ada | 42 |\n", "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("| property | value |\n| age | 42 |\n| name | Ada |\n", result);
        }

        [TestMethod]
        public void SingleColumnHorizontalTableCanBeConvertedBack()
        {
            var success = TableTransformer.TryTransform("| name |\n| Ada |", "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("| property | value |\n| name | Ada |", result);
        }

        [TestMethod]
        public void VerticalTablePreservesEscapedPipeAndEmptyValue()
        {
            var success = TableTransformer.TryTransform("| property | value |\r| a\\|b | |\r| c | d |", "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("| a\\|b | c |\r|  | d |", result);
        }

        [TestMethod]
        public void EvenBackslashesBeforeDelimiterDoNotEscapeIt()
        {
            var success = TableTransformer.TryTransform("| a | b |\n| one\\\\| two |", "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("| property | value |\n| a | one\\\\ |\n| b | two |", result);
        }

        [TestMethod]
        public void HorizontalTableRemovesBlankLinesAndUsesTableIndentation()
        {
            var input = "\r\n  \t\r\n    | name | age |\r\n\t  \r\n    | Ada | 42 |\r\n  \r\n";
            var success = TableTransformer.TryTransform(input, "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("    | property | value |\r\n    | age | 42 |\r\n    | name | Ada |\r\n", result);
        }

        [TestMethod]
        public void VerticalTableRemovesBlankLinesWithoutAddingTrailingNewline()
        {
            var input = " \n  | property | value |\n\n  | z | first |\n \t\n  | a | second |\n  ";
            var success = TableTransformer.TryTransform(input, "property", "value", out var result, out var error);

            Assert.IsTrue(success, error);
            Assert.AreEqual("  | z | a |\n  | first | second |", result);
        }

        [TestMethod]
        [DataRow(data: "")]
        [DataRow(" \n\t\n ")]
        [DataRow("\n| a | b |\n \n")]
        [DataRow("| a | b |")]
        [DataRow("| a | b |\n| one |")]
        [DataRow("| a | b |\n| one | two | extra |")]
        [DataRow("\n| property | value |\n\n| a | 1 |\nnot a row\n ")]
        [DataRow("| property | value |\n| a | 1 |\nnot a row")]
        [DataRow("| property | value |\n| a | 1 |\n| b | 2 | extra |")]
        [DataRow("| a | b | c |\n| one | two | three |\n| four | five | six |")]
        [DataRow("| a | b |\n| one | two\\|")]
        public void InvalidInputIsRejectedWithoutOutput(string input)
        {
            var success = TableTransformer.TryTransform(input, "property", "value", out var result, out var error);

            Assert.IsFalse(success);
            Assert.IsNull(result);
            Assert.IsFalse(string.IsNullOrEmpty(error));
        }

        [TestMethod]
        public void InvalidConfiguredHeaderIsRejected()
        {
            var success = TableTransformer.TryTransform("| a | b |\n| one | two |", "bad|header", "value", out var result, out var error);

            Assert.IsFalse(success);
            Assert.IsNull(result);
            Assert.IsFalse(string.IsNullOrEmpty(error));
        }
    }
}
