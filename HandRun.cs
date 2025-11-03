// Code by: Gus Santaella

//Changed top clamp values from 270 to 340 to allow extra curl
// Adjusted max curl values to convert to servo rotation settings, also to 240
//Curl quaternion in part from proximal -> distal changed to metacarpal -> distal

using UnityEngine;
using Leap;
using Leap.Unity;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
//using System.Diagnostics;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
//using System.IO.Stream;
//using System.IO.StreamWriter;


public class FingerRotationCalculator : MonoBehaviour
{
    public LeapProvider leapProvider;
    
    // Socket Initialization

    private bool showLeftRightDistinction = false;
    private bool showConsoleRotations = true;

    private bool showServoValues = true;

    private bool recordMotion = true;

    private string filePath = "SavedMotions/" + DateTime.Now.ToString(@"MM-dd-yyyy h\:mm tt");

    private List<string> motions = new List<string>();

    private bool useSocket = true;

    private bool readFromFile = false;

    

    public string serverAddress = "192.168.55.1";
    public int serverPort = 50007;
    TcpClient client;

    // End of Socket Initialization

    
    private string rotationDataUni = null;

    private int file_iterator = 0;

    private bool indexDemo = false;

    //private string message;


    private void createFile(string filePath) {
        using (FileStream fs = File.Create(filePath)) {}
    }

    private void OnEnable()
    {
        if (leapProvider != null) {
            leapProvider.OnUpdateFrame += OnUpdateFrame;
        }
        else {
            UnityEngine.Debug.LogError("LeapProvider is not assigned!");
        }

        if (recordMotion) {
            createFile(filePath);
        }

        if (readFromFile) {
            using (StreamReader r = new StreamReader(filePath)) {
                string line;
                while ((line = r.ReadLine()) != null) {
                    motions.Add(line);
                }
            }
        }

    }

    private void OnDisable()
    {
        if (leapProvider != null)
            leapProvider.OnUpdateFrame -= OnUpdateFrame;
    }


    private void OnUpdateFrame(Frame frame)
    {   
        //Stopwatch stopwatch;

        //StringBuilder rotationDataBuilder = new StringBuilder();
        if (readFromFile) {
            string fingerRotData;
            if (file_iterator < motions.Count) {
                fingerRotData = motions[file_iterator]; // could post-increment here??
                file_iterator++;
                if (useSocket) {
                        UnityEngine.Debug.Log("Sending: " + fingerRotData);
                        ConnectToServer(fingerRotData);
                        Thread.Sleep(20); // maybe don't need this idk
                        //Thread.Sleep(50);
                    }
            } else {
                UnityEngine.Debug.Log("Sent all Servo Commands");
                UnityEngine.Debug.Log("ALL MOTIONS: " + motions);

            }
        } else {

            foreach (Hand hand in frame.Hands) {   
                if (hand.IsLeft) {
                    Thread.Sleep(20);
                    if (showLeftRightDistinction)
                    {
                        UnityEngine.Debug.Log("We got a left hand");
                    }
                }
                
                if (hand.IsRight) {
                    // Initialize the stopwatch
                    //stopwatch = new Stopwatch();

                    // Start measuring time
                    //stopwatch.Start();

                    string fingerRotData = CalculateFingerRotation(hand);
                    //string fingerRotData = "Hey";

                    Thread.Sleep(20);

                    // Stop measuring time
                    //stopwatch.Stop();

                    // Get the elapsed time
                    //TimeSpan elapsedTime = stopwatch.Elapsed;

                    // Output the elapsed time to the console
                    //UnityEngine.Debug.Log("Elapsed Time: " + elapsedTime.ToString());
                    
                    
                    if (showLeftRightDistinction)
                    {
                        UnityEngine.Debug.Log("We got a right hand");
                    }

                    if (recordMotion) {
                        using (StreamWriter w = File.AppendText(filePath)) {
                            w.WriteLine(fingerRotData + DateTime.Now.ToString(@"HH:mm:ss"));
                        }
                    }

                    if (useSocket) {
                        rotationDataUni = fingerRotData;
                        ConnectToServer(rotationDataUni);
                        //Thread.Sleep(50);
                    }
                }  
                
            }  
        }
    }
        
    private void OnUpdateHand(Hand _hand)
    {
        if (_hand != null)
        {
            foreach (Finger finger in _hand.Fingers)
            {
                UnityEngine.Debug.Log("Finger Type: " + finger.Type.ToString());
                UnityEngine.Debug.Log("Finger Position: " + finger.TipPosition);
                UnityEngine.Debug.Log("Finger Rotation: " + finger.Direction);
                UnityEngine.Debug.Log("Hand Direction: " + _hand.Direction);
            }
        }
        else
        {
            UnityEngine.Debug.LogWarning("Hand is null.");
        }
    }

    private string CalculateFingerRotation(Hand hand)
{
    StringBuilder fingerRotationData = new StringBuilder();

    Vector3 handAxis = hand.Direction;

    Arm arm = hand.Arm;
    Vector3 armDirection = arm.Direction;

    //Debug.Log("Arm Direction: " + armDirection);

    Quaternion wristRotation = Quaternion.FromToRotation(armDirection, handAxis);

    Vector3 wristRotationAngles = wristRotation.eulerAngles;


    if(wristRotationAngles.x <= 360 && wristRotationAngles.x >= 310) {
        wristRotationAngles.x = wristRotationAngles.x - 360;
    }

    //UnityEngine.Debug.Log("Wrist rotation relative to arm axis without phase angle: " + wristRotationAngles.x);

    Vector3 WristServoMotion;
        WristServoMotion.x = 0f;
        WristServoMotion.y = 0f;
        WristServoMotion.z = 0f;

    WristServoMotion.x = Mathf.Round((0.00625f*wristRotationAngles.x + 0.5f)*100f)/100f;

    //UnityEngine.Debug.Log("Number w/o rounding: " + (0.00625*wristRotationAngles.x + 0.5));



    //UnityEngine.Debug.Log("Wrist servo motion: " + WristServoMotion.x);

    // Original
    //WristServoMotion.x = Mathf.Clamp(WristServoMotion.x, 0f, 1f);

    // New
    WristServoMotion.x = Mathf.Clamp(WristServoMotion.x, .35f, .55f);


    

    Vector3 handForward = handAxis;
    Vector3 handRight = Vector3.Cross(handForward, Vector3.up).normalized;
    Vector3 handUp = hand.PalmNormal;


    foreach (Finger finger in hand.Fingers)
    {

        //UnityEngine.Debug.Log("Finger Type: " + finger.Type.ToString());

        //Different logic will be required for the z (wiggle) axis
        // Issues with z axis when curling
        // Different gains for each finger and each axis.

        float phaseAngle_net = 90f;

        
        Vector3 fingerDirectionPrev = finger.Direction;
        
        //Finger bone inside of hand
        Vector3 fingerDirection_Metacarpal = finger.Bone(Bone.BoneType.TYPE_METACARPAL).Direction.normalized;

        //First bone of finger (closest to hand)
        Vector3 fingerDirection_Proximal = finger.Bone(Bone.BoneType.TYPE_PROXIMAL).Direction.normalized;

        //Second bone of finger (in the middle). Thumb does not have one
        Vector3 fingerDirection_Intermediate = finger.Bone(Bone.BoneType.TYPE_INTERMEDIATE).Direction.normalized;

        //Third and last bast bone of finger (where finger tip is)
        Vector3 fingerDirection_Distal = finger.Bone(Bone.BoneType.TYPE_DISTAL).Direction.normalized;


        //Curl quaternion
        //Quaternion fingerRotation = Quaternion.FromToRotation(fingerDirection_Metacarpal, fingerDirection_Distal);
        Quaternion fingerRotation = Quaternion.FromToRotation(fingerDirection_Proximal, fingerDirection_Distal);
        Vector3 rotationAngles = fingerRotation.eulerAngles;

        // Wiggle quaternion
        Quaternion fingerWiggle = Quaternion.FromToRotation(fingerDirection_Metacarpal, fingerDirection_Proximal);
        Vector3 wiggleAngles = fingerWiggle.eulerAngles;

        rotationAngles.y = rotationAngles.y % 360f;
        
        // OG CODE
        // if(rotationAngles.y <= 360 && rotationAngles.y >= 355) {
        //     rotationAngles.y = rotationAngles.y - 360;
        // }

       //Attempt to fix
       // if (finger.Type.ToString() == "TYPE_PINKY") {
        //     if(rotationAngles.y <= 360 && rotationAngles.y >= 330) {
        //     rotationAngles.y = rotationAngles.y - 360;
        // } else {
        //     if(rotationAngles.y <= 360 && rotationAngles.y >= 355) {
        //     rotationAngles.y = rotationAngles.y - 360;
        //     }
        // }
        // }

        if(rotationAngles.y <= 360 && rotationAngles.y >= 330) {
             rotationAngles.y = rotationAngles.y - 360;
         }

        

        if(wiggleAngles.z <= 360 && wiggleAngles.z >= 320) {
            wiggleAngles.z = wiggleAngles.z - 360 ;
        }


        
        
    
        //rotationAngles.x += phaseAngle_net;
        rotationAngles.y += phaseAngle_net;
        //rotationAngles.z += phaseAngle_net;

        //Shows console rotations prior to conversion into servo commands

          rotationAngles = new Vector3(
               Mathf.Clamp(rotationAngles.x, 90f, 340f),
               Mathf.Clamp(rotationAngles.y, 90f, 340f),
               Mathf.Clamp(rotationAngles.z, 90f, 340f)
           );

           wiggleAngles = new Vector3(
               Mathf.Clamp(wiggleAngles.x, -15f, 15f),
               Mathf.Clamp(wiggleAngles.y, -15f, 15f),
               Mathf.Clamp(wiggleAngles.z, -15f, 15f)
           );


        if (showConsoleRotations)
            {   
 
                UnityEngine.Debug.Log("Finger Type: " + finger.Type.ToString());
                UnityEngine.Debug.Log("Finger rotation relative to hand axis with phase angle: " + rotationAngles);
                //UnityEngine.Debug.Log("Finger wiggle angles relative to metacarpal:" + wiggleAngles);

                Vector3 palmDirection = handAxis.normalized;
                Quaternion handRotation = Quaternion.LookRotation(palmDirection, Vector3.forward);
    

            }


        // Takes finger rotation data and converts it to servo coordinates, where 0 is full hand extension and 1 is max curl.


        // VR Setting:
        int maxCurl_INDEX = 220;
        int dividerCurl_INDEX = 90 - maxCurl_INDEX;

        int maxCurl_MIDDLE = 230;
        int dividerCurl_MIDDLE = 90 - maxCurl_MIDDLE;

        int maxCurl_RING = 240;
        int dividerCurl_RING = 90 - maxCurl_RING;


//was 220
        int maxCurl_PINKY = 240;
        int dividerCurl_PINKY = 90 - maxCurl_PINKY;



        int maxCurl_THUMB = 30;
        int dividerCurl_THUMB = maxCurl_THUMB/2;


        int maxWiggle_INDEX = 15;
        int dividerWiggle_INDEX = maxWiggle_INDEX*2;

        int maxWiggle_MIDDLE = 15;
        int dividerWiggle_MIDDLE = maxWiggle_INDEX*2;

        int maxWiggle_RING = 15;
        int dividerWiggle_RING = maxWiggle_RING*2;

        int maxWiggle_PINKY = 15;
        int dividerWiggle_PINKY = maxWiggle_PINKY*2;

        int maxWiggle_THUMB = 20;
        int dividerWiggle_THUMB = maxWiggle_THUMB;


        float Gain_Curl_Index = 1.25f;
        float Gain_Curl_Middle = 1.25f;
        float Gain_Curl_Ring = 1.25f;
        float Gain_Curl_Pinky = 1.25f;
        float Gain_Curl_Thumb = 1;

        float Gain_Wiggle_Index = 1;
        float Gain_Wiggle_Middle = 1;
        float Gain_Wiggle_Ring = 1;
        float Gain_Wiggle_Pinky = 1f;
        float Gain_Wiggle_Thumb = 1;

        Vector3 ServoMotion;
        ServoMotion.x = 0f;
        ServoMotion.y = 0f;
        ServoMotion.z = 0f;

        // float offset_Wiggle_Index = +2.93f;
        // float offset_Wiggle_Middle = -3.53f;
        // float offset_Wiggle_Ring = -6.36f;
        // float offset_Wiggle_Pinky = -11.04f;
        // float offset_Wiggle_Thumb = 0f;

        float offset_Wiggle_Index = 0f;
        float offset_Wiggle_Middle = 0f;
        float offset_Wiggle_Ring = 0f;
        float offset_Wiggle_Pinky = 0f;
        float offset_Wiggle_Thumb = 0f;



        

        if (finger.Type.ToString() == "TYPE_INDEX"){
            //ServoMotion.x = Mathf.Round(((rotationAngles.x - 270) / (-180))*100f)/100f;

            rotationAngles = Gain_Curl_Index*rotationAngles;

            rotationAngles = new Vector3(
               Mathf.Clamp(rotationAngles.x, 90f, 340f),
               Mathf.Clamp(rotationAngles.y, 90f, 340f),
               Mathf.Clamp(rotationAngles.z, 90f, 340f)
           );

            ServoMotion.y = Mathf.Round(((rotationAngles.y - maxCurl_INDEX) / dividerCurl_INDEX)*100f)/100f;

            ServoMotion.y = Mathf.Clamp(ServoMotion.y, 0f, 1f);


            wiggleAngles.z = wiggleAngles.z + offset_Wiggle_Index;
            wiggleAngles.z = Mathf.Clamp(wiggleAngles.z, -15f, 15f);
            //UnityEngine.Debug.Log("Finger rotation relative to hand axis with phase angle (2): " + wiggleAngles);



            ServoMotion.z = Mathf.Round((-(Gain_Wiggle_Index*wiggleAngles.z - maxWiggle_INDEX) / (dividerWiggle_INDEX))*100f)/100f;
            ServoMotion.z = Mathf.Clamp(ServoMotion.z, 0f, 1f);
        } else if (finger.Type.ToString() == "TYPE_MIDDLE") {
            //ServoMotion.x = Mathf.Round(((rotationAngles.x - 270) / (-180))*100f)/100f;

            rotationAngles = Gain_Curl_Middle*rotationAngles;

            rotationAngles = new Vector3(
               Mathf.Clamp(rotationAngles.x, 90f, 340f),
               Mathf.Clamp(rotationAngles.y, 90f, 340f),
               Mathf.Clamp(rotationAngles.z, 90f, 340f)
           );

            ServoMotion.y = Mathf.Round(((rotationAngles.y - maxCurl_MIDDLE) / dividerCurl_MIDDLE)*100f)/100f;
            ServoMotion.y = Mathf.Clamp(ServoMotion.y, 0f, 1f);


            wiggleAngles.z = wiggleAngles.z + offset_Wiggle_Middle;
            wiggleAngles.z = Mathf.Clamp(wiggleAngles.z, -15f, 15f);

            ServoMotion.z = Mathf.Round((-(Gain_Wiggle_Middle*wiggleAngles.z - maxWiggle_MIDDLE) / (dividerWiggle_MIDDLE))*100f)/100f;
            ServoMotion.z = Mathf.Clamp(ServoMotion.z, 0f, 1f);
        } else if (finger.Type.ToString() == "TYPE_RING") {
            //ServoMotion.x = Mathf.Round(((rotationAngles.x - 270) / (-180))*100f)/100f;

            rotationAngles = Gain_Curl_Ring*rotationAngles;

            rotationAngles = new Vector3(
               Mathf.Clamp(rotationAngles.x, 90f, 340f),
               Mathf.Clamp(rotationAngles.y, 90f, 340f),
               Mathf.Clamp(rotationAngles.z, 90f, 340f)
           );

            ServoMotion.y = Mathf.Round(((rotationAngles.y - maxCurl_RING) / dividerCurl_RING)*100f)/100f;
            ServoMotion.y = Mathf.Clamp(ServoMotion.y, 0f, 1f);

            wiggleAngles.z = wiggleAngles.z + offset_Wiggle_Ring;
            wiggleAngles.z = Mathf.Clamp(wiggleAngles.z, -10f, 10f);

            ServoMotion.z = Mathf.Round((-(Gain_Wiggle_Ring*wiggleAngles.z - maxWiggle_RING) / (dividerWiggle_RING))*100f)/100f;
            ServoMotion.z = Mathf.Clamp(ServoMotion.z, 0f, 1f);
        } else if (finger.Type.ToString() == "TYPE_PINKY") {
            //ServoMotion.x = Mathf.Round(((rotationAngles.x - 270) / (-180))*100f)/100f;

            rotationAngles = Gain_Curl_Pinky*rotationAngles;

            rotationAngles = new Vector3(
               Mathf.Clamp(rotationAngles.x, 90f, 340f),
               Mathf.Clamp(rotationAngles.y, 90f, 340f),
               Mathf.Clamp(rotationAngles.z, 90f, 340f)
           );

            ServoMotion.y = Mathf.Round(((rotationAngles.y - maxCurl_PINKY) / dividerCurl_PINKY)*100f)/100f;
            ServoMotion.y = Mathf.Clamp(ServoMotion.y, 0f, 1f);

            wiggleAngles.z = wiggleAngles.z + offset_Wiggle_Pinky;
            wiggleAngles.z = Mathf.Clamp(wiggleAngles.z, -15f, 15f);

            ServoMotion.z = Mathf.Round((-(Gain_Wiggle_Pinky*wiggleAngles.z - maxWiggle_PINKY) / (dividerWiggle_PINKY))*100f)/100f;
            ServoMotion.z = Mathf.Clamp(ServoMotion.z, 0f, 1f);

        } else if (finger.Type.ToString() == "TYPE_THUMB") {
            //ServoMotion.x = Mathf.Round(((rotationAngles.x - 270) / (-180))*100f)/100f;

            //fingerDirection_Proximal

            //UnityEngine.Debug.Log("Thumb proximal: " + fingerDirection_Proximal);
            //UnityEngine.Debug.Log("Thumb distal: " + fingerDirection_Distal);
            //UnityEngine.Debug.Log("Thumb intermediate: " + fingerDirection_Intermediate);

            Quaternion fingerRotationThumb = Quaternion.FromToRotation(fingerDirection_Proximal, fingerDirection_Distal);
            Vector3 rotationAnglesThumb = fingerRotationThumb.eulerAngles;

            rotationAnglesThumb = Gain_Curl_Thumb*rotationAnglesThumb;

            //UnityEngine.Debug.Log("Thumb rotation: " + rotationAnglesThumb);

            rotationAnglesThumb = new Vector3(
               Mathf.Clamp(rotationAnglesThumb.x, 15f, 30f),
               Mathf.Clamp(rotationAnglesThumb.y, 15f, 30f),
               Mathf.Clamp(rotationAnglesThumb.z, 15f, 30f)
           );

            ServoMotion.y = Mathf.Round(((-rotationAnglesThumb.x + maxCurl_THUMB) / dividerCurl_THUMB)*100f)/100f;
            ServoMotion.y = Mathf.Clamp(ServoMotion.y, 0f, 1f);

            //UnityEngine.Debug.Log("Servo Motion: " + ServoMotion.y );

            //Placeholder assuming intrinsic motion

            // Wiggle rotation


            Quaternion fingerWiggleThumb = Quaternion.FromToRotation(handForward, fingerDirection_Proximal);
            Vector3 wiggleAnglesThumb = fingerWiggleThumb.eulerAngles;

            wiggleAnglesThumb = Gain_Wiggle_Thumb*wiggleAnglesThumb;

            if(wiggleAnglesThumb.x <= 360 && wiggleAnglesThumb.x >= 330) {
                wiggleAnglesThumb.x = wiggleAnglesThumb.x - 360 ;
            }

            

            //UnityEngine.Debug.Log("Thumb wiggle: " + wiggleAnglesThumb);

            wiggleAnglesThumb = new Vector3(
               Mathf.Clamp(wiggleAnglesThumb.x, 0f, 20f),
               Mathf.Clamp(wiggleAnglesThumb.y, 0f, 20f),
               Mathf.Clamp(wiggleAnglesThumb.z, 0f, 20f)
           );

            // wiggleAngles.z = wiggleAngles.z + offset_Wiggle_Thumb;
            // wiggleAngles.z = Mathf.Clamp(wiggleAngles.z, -15f, 15f);

            ServoMotion.z = Mathf.Round((Gain_Wiggle_Thumb*wiggleAnglesThumb.x / (dividerWiggle_THUMB))*100f)/100f;
            ServoMotion.z = Mathf.Clamp(ServoMotion.z, 0f, 1f);
        }


        fingerRotationData.Append(ServoMotion.y).Append(",").Append(ServoMotion.z).Append(",");
    }

    fingerRotationData.Append(WristServoMotion.x).Append(";");

    if(showServoValues) {

        UnityEngine.Debug.Log("Servo values: " + fingerRotationData);
    }

    //motions.add(fingerRotationData.ToString());
    return fingerRotationData.ToString();
}

    void ConnectToServer(string message)
    {
        try
        {
            client = new TcpClient(serverAddress, serverPort);
            UnityEngine.Debug.Log("Connected to server.");
            
            // Start sending data to the server
            SendMessageToServer(message);
        }
        catch (SocketException e)
        {
            UnityEngine.Debug.Log($"SocketException: {e}");
        }
    }

    void SendMessageToServer(string message)
    {
        NetworkStream stream = client.GetStream();
        byte[] data = Encoding.UTF8.GetBytes(message);
        stream.Write(data, 0, data.Length);
        UnityEngine.Debug.Log("Message sent to server: " + message);

        
        // Read response from server if needed
        // Waits and reads response from server
        byte[] responseData = new byte[client.ReceiveBufferSize];
        int bytesRead = stream.Read(responseData, 0, client.ReceiveBufferSize);

        string response = Encoding.UTF8.GetString(responseData, 0, bytesRead);

        // Keep reading until "Ready" is received or until the stream is closed
        while (!response.Contains("Ready"))
        {
            bytesRead = stream.Read(responseData, 0, client.ReceiveBufferSize);
            response += Encoding.UTF8.GetString(responseData, 0, bytesRead);
        }

        UnityEngine.Debug.Log("Response from server: " + response);

        stream.Close();
    }

    void OnDestroy()
    {
        if (client != null)

            client.Close();
    }

    //void OnApplicationQuit() {

    //    using (Stream stream = File.Open(filePath, append ? FileMode.Append : FileMode.Create))

    //}


}