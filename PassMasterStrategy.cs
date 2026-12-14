namespace PassMaster.Strategy;

public sealed class PassMasterStrategy : ISkipStrategy
{
    private const int Subjects = 6;
    
    private const int HypothesisCount = 1 + Subjects + Subjects * (Subjects - 1);

    private const int RandomHypothesis = 0;
    private const int FirstAskIfA = 1;
    private const int FirstXor = 1 + Subjects;
    
    private const double MaxAskProbability = 0.007;

    private readonly double[,] _weights = new double[Subjects, HypothesisCount];
    private readonly int[] _hypothesisA = new int[HypothesisCount];
    private readonly int[] _hypothesisB = new int[HypothesisCount];
    
    private readonly bool[] _qPrev = new bool[Subjects];
    private readonly bool[] _nextQ = new bool[Subjects];

    public string Name => "PassMaster";

    public PassMasterStrategy()
    {
        InitializeHypotheses();
        Reset();
    }

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        if (day == 0)
        {
            Reset();
        }
        else
        {
            UpdateFromYesterday(day, history);
        }

        return MakeDecisions();
    }

    private void Reset()
    {
        for (int s = 0; s < Subjects; s++)
        {
            _qPrev[s] = false;

            for (int h = 0; h < HypothesisCount; h++)
            {
                _weights[s, h] = PriorWeight(h);
            }
        }
    }

    private void InitializeHypotheses()
    {
        _hypothesisA[RandomHypothesis] = -1;
        _hypothesisB[RandomHypothesis] = -1;

        int index = FirstAskIfA;
        for (int a = 0; a < Subjects; a++)
        {
            _hypothesisA[index] = a;
            _hypothesisB[index] = -1;
            index++;
        }

        for (int a = 0; a < Subjects; a++)
        {
            for (int b = 0; b < Subjects; b++)
            {
                if (b == a)
                {
                    continue;
                }

                _hypothesisA[index] = a;
                _hypothesisB[index] = b;
                index++;
            }
        }
    }

    private static double PriorWeight(int hypothesis)
    {
        if (hypothesis == RandomHypothesis)
        {
            return 1.0 / 3.0;
        }

        if (hypothesis < FirstXor)
        {
            return 1.0 / 18.0;
        }

        return 1.0 / 90.0;
    }

    private void UpdateFromYesterday(int day, IReadOnlyStudentHistory history)
    {
        int observedDay = day - 1;
        
        for (int s = 0; s < Subjects; s++)
        {
            if (!history.Attended(observedDay, (Subject)s))
            {
                continue;
            }

            bool? asked = history.WasAsked(observedDay, (Subject)s);
            if (asked.HasValue)
            {
                UpdateWeights(s, asked.Value);
            }
        }
        
        for (int s = 0; s < Subjects; s++)
        {
            bool attended = history.Attended(observedDay, (Subject)s);
            bool? asked = attended ? history.WasAsked(observedDay, (Subject)s) : null;
            
            _nextQ[s] = asked ?? false;
        }

        Array.Copy(_nextQ, _qPrev, Subjects);
    }

    private void UpdateWeights(int subject, bool asked)
    {
        double sum = 0.0;

        for (int h = 0; h < HypothesisCount; h++)
        {
            double probability = AskProbability(subject, h);
            double likelihood = asked ? probability : 1.0 - probability;

            _weights[subject, h] *= likelihood;
            sum += _weights[subject, h];
        }
        
        if (sum <= 0.0 || double.IsNaN(sum))
        {
            for (int h = 0; h < HypothesisCount; h++)
            {
                _weights[subject, h] = PriorWeight(h);
            }

            return;
        }

        for (int h = 0; h < HypothesisCount; h++)
        {
            _weights[subject, h] /= sum;
        }
    }

    private double AskProbability(int subject, int hypothesis)
    {
        if (hypothesis == RandomHypothesis)
        {
            return 0.5;
        }

        int a = _hypothesisA[hypothesis];

        if (hypothesis < FirstXor)
        {
            return _qPrev[a] ? 1.0 : 0.0;
        }

        int b = _hypothesisB[hypothesis];
        return (_qPrev[a] ^ _qPrev[b]) ? 1.0 : 0.0;
    }

    private double PosteriorAskProbability(int subject)
    {
        double result = 0.0;

        for (int h = 0; h < HypothesisCount; h++)
        {
            result += _weights[subject, h] * AskProbability(subject, h);
        }

        return result;
    }

    private bool[] MakeDecisions()
    {
        var decisions = new bool[Subjects];

        for (int s = 0; s < Subjects; s++)
        {
            decisions[s] = PosteriorAskProbability(s) > MaxAskProbability;
        }

        return decisions;
    }
}
