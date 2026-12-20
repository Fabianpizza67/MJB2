using CityGame.Network;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>
    /// The Invites tab of F10: make, copy and cancel codes. Admins see all codes and the inviters; an inviter sees only this tab with their own codes.
    /// </summary>
    public partial class AdminPanel
    {
        private string inviteUses = "1";
        private string inviteDays = "7";
        private string inviteNote = string.Empty;
        private string newCode = string.Empty;
        private bool showAllInvites;
        private string cancelArmedFor;
        private float cancelArmedUntil;
        private string inviterName = string.Empty;
        private string[] inviters = new string[0];
        private Vector2 inviterScroll;

        private void RefreshInvites()
        {
            Send(AdminRequest.InviteList, showAllInvites ? "all" : "active", string.Empty, string.Empty);
            if (IsAdmin)
            {
                Send(AdminRequest.InviterList, string.Empty, string.Empty, string.Empty);
            }
        }

        /// <summary>False when the answer is not about invites.</summary>
        private bool OnInviteAnswer(AdminRequest request, string[] answer)
        {
            switch (request)
            {
                case AdminRequest.InviteList:
                    if (tab == InvitesTab)
                    {
                        lines = answer;
                    }
                    return true;
                case AdminRequest.InviterList:
                    inviters = answer;
                    return true;
                case AdminRequest.InviteMake:
                    // Two lines: the text and the code. One line is a refusal.
                    newCode = answer.Length > 1 ? answer[1] : string.Empty;
                    result = answer.Length > 0 ? answer[0] : string.Empty;
                    break;
                case AdminRequest.InviteCancel:
                case AdminRequest.InviterSet:
                    result = string.Join(" ", answer);
                    break;
                default:
                    return false;
            }
            if (tab == InvitesTab)
            {
                RefreshInvites();
            }
            return true;
        }

        private void DrawInvites()
        {
            GUILayout.BeginHorizontal();
            inviteUses = Field("Number of uses", inviteUses, 7, 120f);
            inviteDays = Field("Ends after days (or never)", inviteDays, 6, 190f);
            inviteNote = Field("Note (who is it for)", inviteNote, 100, 330f);
            GUILayout.BeginVertical();
            GUILayout.Label(" ");
            if (GUILayout.Button("Make a code"))
            {
                newCode = string.Empty;
                Send(AdminRequest.InviteMake, inviteUses, inviteDays, inviteNote);
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            if (newCode.Length > 0)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.Label("New code: " + newCode);
                if (GUILayout.Button("Copy", GUILayout.Width(80f)))
                {
                    Copy(newCode);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            bool all = GUILayout.Toggle(showAllInvites, " Also show codes that no longer work");
            if (all != showAllInvites)
            {
                showAllInvites = all;
                RefreshInvites();
            }
            GUILayout.Label("Newest first, times are UTC.");
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.ExpandHeight(true));
            for (int i = 0; i < lines.Length; i++)
            {
                DrawInvite(lines[i].Split('\t'));
            }
            if (lines.Length == 0)
            {
                GUILayout.Label(showAllInvites ? "No codes yet." : "No codes that work now.");
            }
            GUILayout.EndScrollView();
            if (IsAdmin)
            {
                DrawInviters();
            }
        }

        /// <summary>Code, status, uses, end, maker, note.</summary>
        private void DrawInvite(string[] row)
        {
            if (row.Length < 6)
            {
                GUILayout.Label(string.Join(" ", row));
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label(row[0], GUILayout.Width(130f));
            GUILayout.Label(row[1], GUILayout.Width(70f));
            GUILayout.Label(row[2], GUILayout.Width(60f));
            GUILayout.Label(row[3], GUILayout.Width(150f));
            GUILayout.Label(row[4], GUILayout.Width(115f));
            GUILayout.Label(row[5]);
            if (GUILayout.Button("Copy", GUILayout.Width(50f)))
            {
                Copy(row[0]);
            }
            bool armed = cancelArmedFor == row[0] && Time.unscaledTime < cancelArmedUntil;
            GUI.enabled = row[1] == "active";
            if (GUILayout.Button(armed ? "Sure?" : "Cancel", GUILayout.Width(65f)))
            {
                cancelArmedFor = armed ? null : row[0];
                cancelArmedUntil = Time.unscaledTime + 5f;
                if (armed)
                {
                    Send(AdminRequest.InviteCancel, row[0], string.Empty, string.Empty);
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawInviters()
        {
            GUILayout.Label("Inviters may make a few codes of their own here. They get no admin rights.");
            GUILayout.BeginHorizontal();
            inviterName = Field("Username or character name", inviterName, 45, 300f);
            GUILayout.BeginVertical();
            GUILayout.Label(" ");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add inviter", GUILayout.Width(120f)))
            {
                Send(AdminRequest.InviterSet, inviterName, "true", string.Empty);
            }
            if (GUILayout.Button("Remove inviter", GUILayout.Width(120f)))
            {
                Send(AdminRequest.InviterSet, inviterName, "false", string.Empty);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            inviterScroll = GUILayout.BeginScrollView(inviterScroll, GUI.skin.box, GUILayout.Height(90f));
            for (int i = 0; i < inviters.Length; i++)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Select", GUILayout.Width(70f)))
                {
                    inviterName = inviters[i];
                }
                GUILayout.Label(inviters[i]);
                GUILayout.EndHorizontal();
            }
            if (inviters.Length == 0)
            {
                GUILayout.Label("No inviters.");
            }
            GUILayout.EndScrollView();
        }

        private void Copy(string code)
        {
            GUIUtility.systemCopyBuffer = code;
            result = "Copied.";
        }
    }
}
