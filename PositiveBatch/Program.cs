using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PositiveBatch
{
    internal class Program
    {
        private const int BatchLimit = 10;

        static void Main(string[] args)
        {
            PaymentRow paymentRow1 = new PaymentRow
            {
                PaymentRowId = 1,
                Amount = 100.00m
            };

            PaymentRow paymentRow2 = new PaymentRow
            {
                PaymentRowId = 2,
                Amount = -200.00m
            };

            PaymentRow paymentRow3 = new PaymentRow
            {
                PaymentRowId = 3,
                Amount = 300.00m
            };

            List<PaymentRow> paymentRows = new List<PaymentRow>
            {
                paymentRow1,
                paymentRow2,
                paymentRow3
            };

            List<List<PaymentRow>> batches = GetBatches(paymentRows);
        }



        internal static List<List<PaymentRow>> GetBatches(
            List<PaymentRow> paymentRows)
        {
            List<List<PaymentRow>> batches;
            try
            {
                batches = TryToGetEvenly(
                    paymentRows);

            }
            catch (ActionFailedException)
            {
                batches = TryToGetNotEvenlyWithCredits(
                    paymentRows);
            }

            foreach (List<PaymentRow> batch in batches)
            {
                batch.Sort((p1, p2) =>
                {
                    int amountCompare = p1.Amount.CompareTo(p2.Amount);
                    if (amountCompare != 0)
                    {
                        return amountCompare;
                    }

                    int idCompare = p1.PaymentRowId.CompareTo(p2.PaymentRowId);
                    if (idCompare != 0)
                    {
                        return idCompare;
                    }
                    return 0;
                });
            }

            batches.Sort((b1, b2) =>
            {
                if (b1.Count == b2.Count)
                {
                    decimal sum1 = b1.Sum(p => p.Amount);
                    decimal sum2 = b2.Sum(p => p.Amount);

                    return sum1.CompareTo(sum2);
                }
                else
                {
                    return b2.Count.CompareTo(b1.Count);
                }
            });

            return batches;
        }


        private static List<List<PaymentRow>> TryToGetEvenly(
            List<PaymentRow> paymentRows)
        {
            List<PaymentRow> debitPaymentRows = paymentRows
                .Where(p => p.Amount > 0).OrderBy(p => p.Amount).ToList();
            List<PaymentRow> creditPaymentRows = paymentRows
                .Where(p => p.Amount <= 0).OrderBy(p => p.Amount).ToList();

            List<List<PaymentRow>> batches = new List<List<PaymentRow>>();

            while (debitPaymentRows.Count + creditPaymentRows.Count > 0)
            {
                List<PaymentRow> batch = new List<PaymentRow>();

                if (creditPaymentRows.Count == 0)
                {
                    batch.AddRange(debitPaymentRows.Take(BatchLimit));
                    debitPaymentRows = debitPaymentRows.Skip(BatchLimit).ToList();
                }
                else
                {
                    FillEvenBatch(
                        debitPaymentRows, creditPaymentRows, batch);
                }


                batches.Add(batch);
            }

            if (batches.Any(b => b.Sum(p => p.Amount) <= 0))
            {
                throw new ActionFailedException();
            }

            return batches;
        }


        private static void FillEvenBatch(
            List<PaymentRow> debitPaymentRows,
            List<PaymentRow> creditPaymentRows,
            List<PaymentRow> batch)
        {
            while (batch.Count < BatchLimit
                && (debitPaymentRows.Count + creditPaymentRows.Count > 0))
            {
                decimal currentSum = batch.Sum(p => p.Amount);

                if (batch.Count == 0 && creditPaymentRows.Count > 0)
                {
                    PaymentRow creditPayment = creditPaymentRows.First();
                    batch.Add(creditPayment);
                    creditPaymentRows.Remove(creditPayment);
                }
                else if (currentSum > 0)
                {

                    PaymentRow hardestCreditPayment = creditPaymentRows.FirstOrDefault();
                    int numberOfLeftSlots = BatchLimit - batch.Count;

                    decimal leftMaxDebit = debitPaymentRows
                        .Select(p => p.Amount)
                        .OrderByDescending(a => a)
                        .Take(numberOfLeftSlots - 1)
                        .Sum();

                    if (hardestCreditPayment != null &&
                        currentSum + leftMaxDebit + hardestCreditPayment.Amount > 0)
                    {
                        batch.Add(hardestCreditPayment);
                        creditPaymentRows.Remove(hardestCreditPayment);
                    }
                    else
                    {
                        PaymentRow creditPayment = creditPaymentRows
                            .FirstOrDefault(p => currentSum + p.Amount > 0);

                        if (creditPayment != null)
                        {
                            batch.Add(creditPayment);
                            creditPaymentRows.Remove(creditPayment);
                        }
                        else
                        {
                            PaymentRow debitPayment = debitPaymentRows.FirstOrDefault();


                            if (debitPayment != null)
                            {
                                batch.Add(debitPayment);
                                debitPaymentRows.Remove(debitPayment);
                            }
                            else
                            {
                                throw new ActionFailedException();
                            }
                        }
                    }

                }
                else
                {

                    PaymentRow debitPayment = debitPaymentRows
                        .FirstOrDefault(p => p.Amount + currentSum > 0);

                    if (debitPayment != null)
                    {
                        batch.Add(debitPayment);
                        debitPaymentRows.Remove(debitPayment);
                    }
                    else
                    {
                        PaymentRow maxdebitPayment = debitPaymentRows.LastOrDefault();

                        if (maxdebitPayment != null)
                        {
                            if (batch.Count == BatchLimit - 1
                                && maxdebitPayment.Amount + currentSum <= 0)
                            {
                                throw new ActionFailedException();
                            }
                            else
                            {
                                batch.Add(maxdebitPayment);
                                debitPaymentRows.Remove(maxdebitPayment);
                            }
                        }
                        else
                        {
                            throw new ActionFailedException();
                        }

                    }
                }

            }
        }




        private static List<List<PaymentRow>> TryToGetNotEvenlyWithCredits(
            List<PaymentRow> paymentRows)
        {
            List<PaymentRow> debitPaymentRows = paymentRows
                .Where(p => p.Amount > 0).OrderBy(p => p.Amount).ToList();
            List<PaymentRow> creditPaymentRows = paymentRows
                .Where(p => p.Amount <= 0).OrderBy(p => p.Amount).ToList();


            List<List<PaymentRow>> batches = new List<List<PaymentRow>>();

            while (creditPaymentRows.Count > 0)
            {
                List<PaymentRow> batch = new List<PaymentRow>();
                PaymentRow creditPayment = creditPaymentRows.First();
                batch.Add(creditPayment);
                creditPaymentRows.Remove(creditPayment);

                PaymentRow singleDebit = debitPaymentRows
                    .FirstOrDefault(p => p.Amount + creditPayment.Amount > 0);

                List<PaymentRow> lessDebits = debitPaymentRows
                    .Where(p => p.Amount + creditPayment.Amount <= 0)
                    .OrderByDescending(p => p.Amount)
                    .ToList();

                decimal sumLessDebits = 0;

                List<PaymentRow> debitsToAdd = new List<PaymentRow>();

                foreach (PaymentRow lessDebit in lessDebits)
                {
                    decimal sumAddingCurrent = sumLessDebits + lessDebit.Amount;

                    if (sumAddingCurrent + creditPayment.Amount <= 0)
                    {
                        debitsToAdd.Add(lessDebit);
                        sumLessDebits = sumAddingCurrent;

                    }
                    else
                    {
                        int remainingSlots = BatchLimit - debitsToAdd.Count - 1;

                        if (remainingSlots > 0)
                        {
                            decimal remainingForCurrentDebit = sumAddingCurrent + creditPayment.Amount;

                            List<decimal> otherLessDebitSums = new List<decimal>();

                            List<PaymentRow> otherLessDebits = lessDebits
                                .Where(p => p.Amount < lessDebit.Amount)
                                .OrderByDescending(p => p.Amount)
                                .ToList();

                            if (otherLessDebits.Count == 0)
                            {
                                debitsToAdd.Add(lessDebit);
                                sumLessDebits = sumAddingCurrent;
                                break;
                            }
                            else
                            {
                                for (int i = 0; i < otherLessDebits.Count; i++)
                                {
                                    decimal otherLessDebitSum = otherLessDebits
                                        .Skip(i)
                                        .Take(remainingSlots)
                                        .Sum(p => p.Amount);

                                    otherLessDebitSums.Add(otherLessDebitSum);
                                }

                                if (!otherLessDebitSums.Any(o => o + sumLessDebits + creditPayment.Amount > 0
                                    && o + sumLessDebits + creditPayment.Amount < remainingForCurrentDebit))
                                {
                                    debitsToAdd.Add(lessDebit);
                                    sumLessDebits = sumAddingCurrent;
                                    break;
                                }
                            }
                        }
                    }


                }

                if (singleDebit != null
                    && (debitsToAdd.Count == 0
                        || sumLessDebits >= singleDebit.Amount
                        || sumLessDebits + creditPayment.Amount <= 0
                        || debitsToAdd.Count > BatchLimit - batch.Count))
                {
                    batch.Add(singleDebit);
                    debitPaymentRows.Remove(singleDebit);

                }
                else if (debitsToAdd.Count > 0
                    && debitsToAdd.Count <= BatchLimit - batch.Count)
                {
                    batch.AddRange(debitsToAdd);
                    foreach (PaymentRow d in debitsToAdd)
                    {
                        debitPaymentRows.Remove(d);
                    }
                }

                decimal batchSum = batch.Sum(p => p.Amount);

                if (batchSum <= 0)
                {
                    throw new ActionFailedException();
                }
                else if (batch.Count < BatchLimit)
                {
                    List<PaymentRow> additionalCredits = creditPaymentRows
                        .Where(p => p.Amount + batchSum > 0).ToList();

                    foreach (PaymentRow additionalCredit in additionalCredits)
                    {
                        decimal currentSum = batch.Sum(p => p.Amount);
                        if (batch.Count < BatchLimit && currentSum + additionalCredit.Amount > 0)
                        {
                            batch.Add(additionalCredit);
                            creditPaymentRows.Remove(additionalCredit);
                        }
                    }
                }

                if (batch.Count
                    + creditPaymentRows.Count
                    + debitPaymentRows.Count <= BatchLimit
                    && creditPaymentRows.Count + debitPaymentRows.Count > 0)
                {
                    decimal remainingCreditsSum = creditPaymentRows.Sum(p => p.Amount);
                    decimal remainingDebitsSum = debitPaymentRows.Sum(p => p.Amount);
                    decimal currentBatchSum = batch.Sum(p => p.Amount);

                    if (currentBatchSum + remainingCreditsSum + remainingDebitsSum > 0)
                    {
                        batch.AddRange(creditPaymentRows);
                        batch.AddRange(debitPaymentRows);
                        creditPaymentRows.Clear();
                        debitPaymentRows.Clear();
                    }
                }

                batches.Add(batch);
            }


            while (debitPaymentRows.Count > 0)
            {
                List<PaymentRow> batch = new List<PaymentRow>();
                batch.AddRange(debitPaymentRows.Take(BatchLimit));
                debitPaymentRows = debitPaymentRows.Skip(BatchLimit).ToList();
                batches.Add(batch);
            }

            return batches;
        }


    }
}
