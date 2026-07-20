using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PositiveBatch
{

    [TestClass]
    public class GetBatchesTests
    {

        private static PaymentRow CreatePaymentRow(int id, decimal amount)
        {
            return new PaymentRow
            {
                PaymentRowId = id,
                Amount = amount,
            };
        }

        private static List<PaymentRow> CreatePaymentRows(params decimal[] amounts)
        {
            return amounts.Select((amount, index) => CreatePaymentRow(index + 1, amount)).ToList();
        }

        private static void AssertAllPaymentsExistInBatches(List<PaymentRow> payments, List<List<PaymentRow>> batches)
        {
            var expectedIds = payments.Select(p => p.PaymentRowId).OrderBy(id => id).ToList();
            var actualIds = batches.SelectMany(b => b).Select(p => p.PaymentRowId).OrderBy(id => id).ToList();
            CollectionAssert.AreEquivalent(expectedIds, actualIds);
        }

        private List<List<PaymentRow>> GetBatches(List<PaymentRow> paymentRows)
        {
            return Program.GetBatches(paymentRows);
        }


        [TestMethod]
        public void Case_AllCredits_Throws()
        {
            // All negative amounts - cannot form positive batches
            var payments = CreatePaymentRows(-100, -200, -300);

            Assert.Throws<ActionFailedException>(() =>
                GetBatches(payments));
        }

        [TestMethod]
        public void Case_NegativeTotalInBatch_Throws()
        {
            // Designed so that a batch cannot be made positive:
            // 1 debit of 10, 10 credits of -5 each => total = 10 - 50 = -40
            // Even though this wouldn't pass the upstream check, test the method in isolation
            var amounts = new List<decimal> { 10 };
            for (int i = 0; i < 10; i++) amounts.Add(-5);
            var payments = CreatePaymentRows(amounts.ToArray());

            Assert.Throws<ActionFailedException>(() =>
                GetBatches(payments));
        }

        [TestMethod]
        public void Case_Fallback_NoCreditCanBeOffset_Throws()
        {
            var payments = CreatePaymentRows(50, -100);

            Assert.Throws<ActionFailedException>(() =>
                GetBatches(payments));
        }

        [TestMethod]
        public void Case_BatchCannotBePositive_AtLimit_Throws()
        {
            // 9 credits of -100 and 1 debit of 50
            // Batch will have 9 items with sum <= 0, and at position 9 (danskeBankBatchLimit-1) 
            // adding the largest debit still won't make it positive
            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(-100);
            amounts.Add(50);
            var payments = CreatePaymentRows(amounts.ToArray());

            Assert.Throws<ActionFailedException>(() =>
                GetBatches(payments));
        }


        [TestMethod]
        public void Case_AllDebitPayments_SingleBatch()
        {
            var payments = CreatePaymentRows(100, 200, 300);

            var batches = GetBatches(payments);

            Assert.AreEqual(1, batches.Count);
            Assert.AreEqual(3, batches[0].Count);
            Assert.IsTrue(batches[0].Sum(p => p.Amount) > 0);
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_AllDebitPayments_MultipleBatches()
        {
            // 12 positive payments should create 2 batches (10 + 2)
            var payments = CreatePaymentRows(10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120);

            var batches = GetBatches(payments);

            Assert.AreEqual(2, batches.Count);
            Assert.AreEqual(10, batches[0].Count);
            Assert.AreEqual(2, batches[1].Count);
            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_AllDebitPayments_ExactlyTenItems()
        {
            var payments = CreatePaymentRows(10, 20, 30, 40, 50, 60, 70, 80, 90, 100);

            var batches = GetBatches(payments);

            Assert.AreEqual(1, batches.Count);
            Assert.AreEqual(10, batches[0].Count);
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_OneCreditOneDebit_SingleBatch()
        {
            // Total = 100 + (-50) = 50 > 0
            var payments = CreatePaymentRows(100, -50);

            var batches = GetBatches(payments);

            Assert.AreEqual(1, batches.Count);
            Assert.AreEqual(2, batches[0].Count);
            Assert.IsTrue(batches[0].Sum(p => p.Amount) > 0);
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_MultipleCreditsAndDebits_AllBatchesPositive()
        {
            // Total = 500 + 300 + 200 + 100 + (-150) + (-100) + (-50) = 800 > 0
            var payments = CreatePaymentRows(500, 300, 200, 100, -150, -100, -50);

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.Count >= 1);
            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_LargeCreditWithLargerDebit_PositiveBatch()
        {
            // Total = 1000 + (-999) = 1 > 0
            var payments = CreatePaymentRows(1000, -999);

            var batches = GetBatches(payments);

            Assert.AreEqual(1, batches.Count);
            Assert.IsTrue(batches[0].Sum(p => p.Amount) > 0);
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_CreditsDistributedAcrossBatches()
        {
            // 11 debits + 2 credits = 13 items, needs multiple batches
            // Debits: 100 each = 1100, Credits: -80 each = -160, Total = 940 > 0
            var amounts = new List<decimal>();
            for (int i = 0; i < 11; i++) amounts.Add(100);
            amounts.Add(-80);
            amounts.Add(-80);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.Count >= 2);
            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_ExactlyAtBatchLimit_WithCredits()
        {
            // 10 items: 9 debits of 100 + 1 credit of -50
            // Total = 900 - 50 = 850 > 0
            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(100);
            amounts.Add(-50);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_MoreThanBatchLimit_WithCredits()
        {
            // 15 items: 12 debits of 100 + 3 credits of -50
            // Total = 1200 - 150 = 1050 > 0
            var amounts = new List<decimal>();
            for (int i = 0; i < 12; i++) amounts.Add(100);
            for (int i = 0; i < 3; i++) amounts.Add(-50);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.Count >= 2);
            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_SingleDebitPayment_SingleBatch()
        {
            var payments = CreatePaymentRows(500);

            var batches = GetBatches(payments);

            Assert.AreEqual(1, batches.Count);
            Assert.AreEqual(1, batches[0].Count);
            Assert.AreEqual(500m, batches[0][0].Amount);
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_CreditFirstThenDebitMakesPositive()
        {
            // Credit -200, then debits 150 + 150 = total 100 > 0
            var payments = CreatePaymentRows(150, 150, -200);

            var batches = GetBatches(payments);

            Assert.AreEqual(1, batches.Count);
            Assert.IsTrue(batches[0].Sum(p => p.Amount) > 0);
            Assert.AreEqual(3, batches[0].Count);
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_MultipleCreditsThenDebitsBalance()
        {
            // Credits: -100, -80, -60. Debits: 200, 150, 50. Total = 160 > 0
            var payments = CreatePaymentRows(200, 150, 50, -100, -80, -60);

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_NoDebitMakesSumPositive_UsesLargestDebit()
        {
            // Credit: -500. Debits: 100, 200, 300, 400. Total = 500 > 0
            // After credit is placed first (sum=-500), no single debit makes sum>0,
            // so the algorithm should pick the largest (400)
            var payments = CreatePaymentRows(100, 200, 300, 400, -500);

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_ZeroAmountTreatedAsCredit()
        {
            // Zero-amount payments (Amount <= 0) go into creditPaymentRows
            // Total = 500 + 0 = 500 > 0
            var payments = CreatePaymentRows(500, 0);

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_EvenDistributionFails_FallbackSucceeds()
        {
            // Total = 9*15 - 3*40 = 135 - 120 = 15 > 0 (passes upstream check)
            // Even distribution fails, but fallback method succeeds
            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(15);
            for (int i = 0; i < 3; i++) amounts.Add(-40);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_Fallback_SingleDebitCoversCredit()
        {
            var amounts = new List<decimal>();
            for (int i = 0; i < 10; i++) amounts.Add(5);
            amounts.Add(101);
            amounts.Add(-100);

            amounts = new List<decimal>();
            for (int i = 0; i < 10; i++) amounts.Add(15);
            amounts.Add(101);
            amounts.Add(-100);
            amounts.Add(-100);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_Fallback_AdditionalCreditsAbsorbed()
        {
            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(15);
            amounts.Add(-40);
            amounts.Add(-40);
            amounts.Add(-5);
            amounts.Add(-5);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_Fallback_LeftoverDebitsFormSeparateBatch()
        {

            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(15);
            amounts.Add(100);
            amounts.Add(-40);
            amounts.Add(-40);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }



        [TestMethod]
        public void Case_Fallback_SumLessDebitsBreaksEarly()
        {
            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(10);
            amounts.Add(50);
            amounts.Add(-30);
            amounts.Add(-30);
            amounts.Add(-30);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_PositiveTotalAndValidPartitionExists_ShouldSucceed()
        {
            // Total = 100 + 4 + (9 * -3) = 104 - 27 = 77 > 0 (passes upstream check)
            // A valid partition exists:
            //   Batch 1: [100, -3×9] = 100 - 27 = 73 > 0 (10 items)
            //   Batch 2: [4]         = 4 > 0              (1 item)

            var payments = CreatePaymentRows(100, 4, -3, -3, -3, -3, -3, -3, -3, -3, -3);

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_DebitsToAddSumNotPositive_ShouldSucceed()
        {
            // Total = 100 + 4 + 3 + (9 * -3) = 107 - 27 = 80 > 0 (passes upstream check)
            // A valid partition exists:
            //   Batch 1: [100, -3×9] = 100 - 27 = 73 > 0 (10 items)
            //   Batch 2: [4, 3]      = 7 > 0              (2 items)

            var payments = CreatePaymentRows(100, 4, 3, -3, -3, -3, -3, -3, -3, -3, -3, -3);

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_EvenDistributionShouldPass_EdgeCaseA()
        {
            var amounts = new List<decimal>()
            {
                -50,-50, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 60
            };

            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            Assert.IsTrue(batches.Take(batches.Count - 1).All(b => b.Count == 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_EvenDistributionShouldPass_EdgeCaseB()
        {
            var amounts = new List<decimal>()
            {
                -100, -100, 101, 15, 11, 11, 11, 11, 11, 11, 11, 11, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1
            };

            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            Assert.IsTrue(batches.Take(batches.Count - 1).All(b => b.Count == 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_EvenDistributionShouldPass_EdgeCase3()
        {
            var amounts = new List<decimal>()
            {
                -50,-50, -13, 4, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 60
            };

            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            Assert.IsTrue(batches.Take(batches.Count - 1).All(b => b.Count == 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }


        [TestMethod]
        public void Case_NotEvenDistributionShouldPass_EdgeCase1()
        {
            var amounts = new List<decimal>()
            {
                -50,-50, -13, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 60
            };

            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_NotEvenDistributionShouldPass_EdgeCase2()
        {
            var amounts = new List<decimal>()
            {
                -50,-50, -13, 3, 3, 3, 2, 2, 1, 1, 1, 1, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 60
            };

            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_NotEvenDistributionShouldPass_EdgeCase3()
        {
            var amounts = new List<decimal>()
            {
                -50,-50, -13, 3, 3, 3, 1, 1, 1, 1, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 60
            };

            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_Fallback_ForLoop_BreakTriggered_SmallerDebitTooWeak()
        {
            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(14);
            amounts.Add(12);
            for (int i = 0; i < 3; i++) amounts.Add(-40);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

        [TestMethod]
        public void Case_Fallback_ForLoop_BreakNotTriggered_SmallerDebitSuffices()
        {

            var amounts = new List<decimal>();
            for (int i = 0; i < 9; i++) amounts.Add(14);
            amounts.Add(13);
            for (int i = 0; i < 3; i++) amounts.Add(-40);
            var payments = CreatePaymentRows(amounts.ToArray());

            var batches = GetBatches(payments);

            Assert.IsTrue(batches.All(b => b.Sum(p => p.Amount) > 0));
            Assert.IsTrue(batches.All(b => b.Count <= 10));
            AssertAllPaymentsExistInBatches(payments, batches);
        }

    }
}
