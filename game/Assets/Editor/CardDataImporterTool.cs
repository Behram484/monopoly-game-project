using UnityEngine;
using System.IO;

#if UNITY_EDITOR
using UnityEditor;

public class CardImporterTool : EditorWindow
{
    private TextAsset csvFile;
    private string savePath = "Assets/Resources/Cards";
    
    [MenuItem("Tools/Card Import Tool")]
    public static void ShowWindow()
    {
        EditorWindow.GetWindow(typeof(CardImporterTool), false, "Card Import Tool");
    }
    
    void OnGUI()
    {
        GUILayout.Label("Card Data Import Tool", EditorStyles.boldLabel);
        
        csvFile = (TextAsset)EditorGUILayout.ObjectField("CSV File", csvFile, typeof(TextAsset), false);
        savePath = EditorGUILayout.TextField("Save Path", savePath);
        
        if(GUILayout.Button("Import Cards"))
        {
            ImportCards();
        }
    }
    
    void ImportCards()
    {
        if (csvFile == null)
        {
            EditorUtility.DisplayDialog("Error", "Please select a CSV file", "OK");
            return;
        }

        // Ensure directory exists
        if (!Directory.Exists(savePath))
        {
            Directory.CreateDirectory(savePath);
        }

        string[] lines = csvFile.text.Split('\n');
        bool isPotLuck = true; // Default is Pot Luck cards
        int cardsCreated = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            
            // Skip empty lines
            if (string.IsNullOrEmpty(line)) continue;
            
            // Detect which type of card is being processed
            if (line.Contains("Pot luck card data"))
            {
                isPotLuck = true;
                continue;
            }
            else if (line.Contains("Opportunity knocks card data"))
            {
                isPotLuck = false;
                continue;
            }
            
            // Skip header lines
            if (line.Contains("Description") || line.Contains("Action")) continue;
            
            string[] values = line.Split(',');
            if (values.Length >= 2)
            {
                string description = values[0].Replace("\"", "").Trim();
                string action = values[1].Replace("\"", "").Trim();
                
                // Create card asset
                CardData cardData = CreateCardAsset(description, action, isPotLuck);
                if (cardData != null)
                {
                    cardsCreated++;
                }
            }
        }
        
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Success", $"Successfully imported {cardsCreated} cards!", "OK");
    }

    private CardData CreateCardAsset(string description, string action, bool isPotLuck)
    {
        // Create ScriptableObject
        CardData cardData = ScriptableObject.CreateInstance<CardData>();
        cardData.cardTitle = description.Length > 20 ? description.Substring(0, 20) + "..." : description;
        cardData.description = description;
        cardData.cardType = isPotLuck ? Card.CardType.Community : Card.CardType.Chance;
        
        // Parse action type and value
        ParseAction(cardData, action);
        
        // Set unique filename
        string cardName = cardData.cardTitle.Replace(" ", "_").Replace(".", "").Replace(",", "");
        string type = isPotLuck ? "PotLuck" : "Opportunity";
        string assetPath = $"{savePath}/{type}_{cardName}.asset";
        
        // Create asset file
        AssetDatabase.CreateAsset(cardData, assetPath);
        return cardData;
    }

    private void ParseAction(CardData card, string action)
    {
        Debug.Log($"Parsing card action: '{action}'");
        
        try {
            // 1. First check for location movement cards - these have highest priority to avoid misidentification
            if (action.Contains("Advance to") || 
                action.Contains("advance to") || 
                action.Contains("Go to ") ||
                action.Contains("go to ") ||
                action.Contains("Move to") ||
                action.Contains("Take a trip"))
            {
                // Special case: Go to Jail is a prison card, not a location movement card
                if (action.Contains("jail") || action.Contains("Jail"))
                {
                    card.actionType = Card.CardActionType.MoveToPrison;
                    card.value = 0;
                    Debug.Log("Identified as a prison card");
                }
                else 
                {
                    card.actionType = Card.CardActionType.MoveToLocation;
                    
                    // Check if includes passing GO reward
                    System.Text.RegularExpressions.Match passGoMatch = 
                        System.Text.RegularExpressions.Regex.Match(action, @"Collect £(\d+)|collect £(\d+)");
                    if (passGoMatch.Success)
                    {
                        string amountStr = passGoMatch.Groups[1].Value;
                        if (string.IsNullOrEmpty(amountStr))
                            amountStr = passGoMatch.Groups[2].Value;
                        
                        int.TryParse(amountStr, out int amount);
                        card.value = amount;
                        Debug.Log($"Position movement card includes passing GO reward: {amount}");
                    }
                    else
                    {
                        // Check for general amount
                        System.Text.RegularExpressions.Match match = 
                            System.Text.RegularExpressions.Regex.Match(action, @"£(\d+)");
                        if (match.Success)
                        {
                            string amountStr = match.Groups[1].Value;
                            int.TryParse(amountStr, out int amount);
                            card.value = amount;
                            Debug.Log($"Position movement card contains amount: {amount}");
                        }
                        else
                        {
                            card.value = 0;
                        }
                    }
                    
                    Debug.Log($"Identified as a position movement card: '{action}'");
                }
                return;
            }
            
            // 2. Get out of jail cards
            if (action.Contains("Get out of jail") || action.Contains("get out of jail"))
            {
                card.actionType = Card.CardActionType.GetOutOfPrison;
                card.value = 0;
                Debug.Log("Identified as a get out of jail card");
                return;
            }
            
            // 3. Payment cards
            if (action.Contains("Pay") || action.Contains("pay") || 
                action.Contains("fine") || action.Contains("Fee") || 
                action.Contains("fee") || action.Contains("cost"))
            {
                card.actionType = Card.CardActionType.PayMoney;
                
                // Check if payment per house
                if (action.Contains("/house") || action.Contains("per house"))
                {
                    card.actionType = Card.CardActionType.PayPerHouse;
                    System.Text.RegularExpressions.Match match = 
                        System.Text.RegularExpressions.Regex.Match(action, @"£(\d+)");
                    string amountStr = match.Success ? match.Groups[1].Value : "0";
                    int.TryParse(amountStr, out int amount);
                    Debug.Log($"Parsed payment amount per house: {amount}");
                    card.value = amount;
                    return;
                }
                
                // Regular payment
                System.Text.RegularExpressions.Match payMatch = 
                    System.Text.RegularExpressions.Regex.Match(action, @"£(\d+)");
                string payAmountStr = payMatch.Success ? payMatch.Groups[1].Value : "0";
                int.TryParse(payAmountStr, out int payAmount);
                Debug.Log($"Parsed payment amount: {payAmount}");
                card.value = payAmount;
                return;
            }
            
            // 4. Money collection cards
            if (action.Contains("Bank pays") || 
                action.Contains("Collect") || action.Contains("collect") ||
                action.Contains("receive") || action.Contains("Receive") ||
                action.Contains("inherit") || action.Contains("Inherit") || 
                action.Contains("dividend") || action.Contains("Dividend") ||
                action.Contains("assets") || action.Contains("Assets") ||
                action.Contains("prize") || action.Contains("Prize") ||
                action.Contains("birthday") || action.Contains("Birthday") ||
                action.Contains("mature") || action.Contains("loan") ||
                action.Contains("dividend"))
            {
                card.actionType = Card.CardActionType.CollectMoney;
                
                // 1. First try simple mode: £number
                System.Text.RegularExpressions.Match match = 
                    System.Text.RegularExpressions.Regex.Match(action, @"£(\d+)");
                if (match.Success)
                {
                    string amountStr = match.Groups[1].Value;
                    int.TryParse(amountStr, out int amount);
                    Debug.Log($"Parsed collection amount (method 1): {amount}");
                    card.value = amount;
                    return;
                }
                
                // 2. Try other formats
                if (action.Contains("Bank error in your favor"))
                {
                    card.value = 0;
                    Debug.Log("Bank error card, setting amount: 200");
                    return;
                }
                
                if (action.Contains("dividend") || action.Contains("Dividend"))
                {
                    card.value = 0;
                    Debug.Log("Dividend card, setting amount: 50");
                    return;
                }
                
                if (action.Contains("matures") || action.Contains("Loan matures"))
                {
                    card.value = 0;
                    Debug.Log("Loan maturity card, setting amount: 150");
                    return;
                }
                
                if (action.Contains("inherit") || action.Contains("Inherit"))
                {
                    card.value = 0;
                    Debug.Log("Inheritance card, setting amount: 200");
                    return;
                }
                
                if (action.Contains("birthday") || action.Contains("Birthday"))
                {
                    card.actionType = Card.CardActionType.Birthday;
                    card.value = 0;
                    Debug.Log("Birthday card, setting amount: 10 (per player)");
                    return;
                }
                
                Debug.LogWarning($"Money collection card could not parse amount: '{action}', setting default value 100");
                card.value = 100;
                return;
            }
            
            // 5. Forward or backward steps
            if (action.Contains("back") || action.Contains("backwards"))
            {
                card.actionType = Card.CardActionType.MoveBack;
                // Extract number
                System.Text.RegularExpressions.Match match = 
                    System.Text.RegularExpressions.Regex.Match(action, @"(\d+) spaces");
                string stepsStr = match.Success ? match.Groups[1].Value : "3";
                int.TryParse(stepsStr, out int steps);
                Debug.Log($"Parsed steps to move back: {steps}");
                card.value = steps;
                return;
            }
            
            if (action.Contains("forward") || action.Contains("forwards") || action.Contains("ahead"))
            {
                card.actionType = Card.CardActionType.MoveForward;
                // Extract number
                System.Text.RegularExpressions.Match match = 
                    System.Text.RegularExpressions.Regex.Match(action, @"(\d+) spaces");
                string stepsStr = match.Success ? match.Groups[1].Value : "3";
                int.TryParse(stepsStr, out int steps);
                Debug.Log($"Parsed steps to move forward: {steps}");
                card.value = steps;
                return;
            }
            
            // Repair cards
            if (action.Contains("repair") || action.Contains("Repair"))
            {
                card.actionType = Card.CardActionType.Repair;
                
                // Extract house repair cost from card description
                System.Text.RegularExpressions.Match match = 
                    System.Text.RegularExpressions.Regex.Match(action, @"£(\d+)/house");
                if (match.Success)
                {
                    string amountStr = match.Groups[1].Value;
                    int.TryParse(amountStr, out int amount);
                    card.value = amount;
                    Debug.Log($"Identified as a repair card, cost per house: {amount}");
                }
                else
                {
                    card.value = 0; // Default value
                    Debug.Log("Identified as a repair card, using default rates");
                }
                return;
            }
            
            // If no conditions match, set default money collection type and log warning
            Debug.LogWarning($"Could not identify card type: '{action}', default set to money collection type, amount 0");
            card.actionType = Card.CardActionType.CollectMoney;
            card.value = 0;
        }
        catch (System.Exception ex) {
            Debug.LogError($"Error parsing card action: {ex.Message}");
            card.actionType = Card.CardActionType.CollectMoney;
            card.value = 0;
        }
    }

    private string ExtractMoneyAmount(string text)
    {
        // Ensure can correctly extract amounts with £ symbol
        return text.Replace("£", "").Trim();
    }
}
#endif
