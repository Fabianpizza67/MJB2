using System;
using UnityEngine;

namespace CityGame.CarTrade
{
    [Serializable]
    public sealed class TheoryQuestion
    {
        public string text;

        /// <summary>The first one is right.</summary>
        public string[] answers;
    }

    /// <summary>The lessons, the questions and the route of the driving test, from Resources/Life/DrivingSchool.json. Only the server uses the answers.</summary>
    [Serializable]
    public sealed class DrivingSchool
    {
        public string[] lessons = new string[0];
        public TheoryQuestion[] questions = new TheoryQuestion[0];

        /// <summary>x, z and 1 for a checkpoint or 0 for a bend.</summary>
        public float[] route = new float[0];

        private static DrivingSchool current;

        public static DrivingSchool Current
        {
            get
            {
                if (current == null)
                {
                    TextAsset file = Resources.Load<TextAsset>("Life/DrivingSchool");
                    if (file == null)
                    {
                        Debug.LogError("[Life] Resources/Life/DrivingSchool.json is missing.");
                    }
                    current = file != null ? JsonUtility.FromJson<DrivingSchool>(file.text) : new DrivingSchool();
                }
                return current;
            }
        }
    }

    /// <summary>One theory exam: which questions, in which order, and how it goes.</summary>
    public sealed class TheoryExam
    {
        private readonly DrivingSchool school;
        private readonly int[] questions;
        private readonly int[][] order;

        public int At { get; private set; }
        public int Right { get; private set; }
        public int Count => questions.Length;
        public bool Done => At >= questions.Length;

        public TheoryExam(DrivingSchool school, int count, System.Random random)
        {
            this.school = school;
            int[] all = Mixed(school.questions.Length, random);
            questions = new int[Math.Min(count, all.Length)];
            order = new int[questions.Length][];
            for (int i = 0; i < questions.Length; i++)
            {
                questions[i] = all[i];
                order[i] = Mixed(school.questions[all[i]].answers.Length, random);
            }
        }

        private static int[] Mixed(int n, System.Random random)
        {
            int[] list = new int[n];
            for (int i = 0; i < n; i++)
            {
                int j = random.Next(i + 1);
                list[i] = list[j];
                list[j] = i;
            }
            return list;
        }

        public string Question => school.questions[questions[At]].text;
        public int Answers => order[At].Length;
        public string Answer(int i) => school.questions[questions[At]].answers[order[At][i]];

        /// <summary>Which of the shown answers is the right one (for the tests).</summary>
        public int RightAnswer => Array.IndexOf(order[At], 0);

        /// <summary>False for an answer that does not exist.</summary>
        public bool Give(int i)
        {
            if (Done || i < 0 || i >= order[At].Length)
            {
                return false;
            }
            Right += order[At][i] == 0 ? 1 : 0;
            At++;
            return true;
        }
    }
}
