import cv2
import mediapipe as mp
import numpy as np
import pickle
from tensorflow.keras.models import load_model
from scipy.spatial.distance import pdist

# Load the trained model
model = load_model('asl-recognition\sign_language_model.h5')

# Load label mapping
with open('asl-recognition\data-full.pkl', 'rb') as file:
    data = pickle.load(file)
label_mapping = data['label_mapping']

# Preprocessing functions from your training script
def normalize_landmarks(landmarks):
    origin = landmarks[0]
    return landmarks - origin

def scale_landmarks(landmarks):
    max_distance = np.max(np.linalg.norm(landmarks - landmarks[0], axis=1))
    return landmarks / max_distance

def compute_pairwise_distances(landmarks):
    return pdist(landmarks, metric='euclidean')

def preprocess_landmarks(landmarks):
    normalized = normalize_landmarks(landmarks)
    scaled = scale_landmarks(normalized)
    pairwise_features = compute_pairwise_distances(scaled).flatten()
    return pairwise_features

# Initialize Mediapipe Hands
mp_drawing = mp.solutions.drawing_utils
mp_drawing_styles = mp.solutions.drawing_styles
mp_hands = mp.solutions.hands

# For webcam input
cap = cv2.VideoCapture(0)
with mp_hands.Hands(
    model_complexity=0,
    min_detection_confidence=0.5,
    min_tracking_confidence=0.5) as hands:
    while cap.isOpened():
        success, image = cap.read()
        if not success:
            print("Ignoring empty camera frame.")
            continue

        # Flip and process image
        image = cv2.flip(image, 1)
        image.flags.writeable = False
        image = cv2.cvtColor(image, cv2.COLOR_BGR2RGB)
        results = hands.process(image)

        # Draw hand landmarks and predict gestures
        image.flags.writeable = True
        image = cv2.cvtColor(image, cv2.COLOR_RGB2BGR)

        if results.multi_hand_landmarks:
            for hand_landmarks in results.multi_hand_landmarks:
                # Extract landmarks as NumPy array
                landmarks = np.array([[lm.x, lm.y, lm.z] for lm in hand_landmarks.landmark], dtype='float32')
                
                # Preprocess landmarks
                features = preprocess_landmarks(landmarks).reshape(1, -1)  # Reshape for model input
                
                # Predict the gesture
                predictions = model.predict(features)
                predicted_label = label_mapping[np.argmax(predictions)]
                
                # Display the predicted label on the webcam feed
                cv2.putText(image, predicted_label, (50, 50), cv2.FONT_HERSHEY_SIMPLEX, 
                            1, (0, 255, 0), 2, cv2.LINE_AA)

                # Draw landmarks
                mp_drawing.draw_landmarks(
                    image,
                    hand_landmarks,
                    mp_hands.HAND_CONNECTIONS,
                    mp_drawing_styles.get_default_hand_landmarks_style(),
                    mp_drawing_styles.get_default_hand_connections_style())
        
        # Show the image
        cv2.imshow('Sign Language Recognition', image)
        if cv2.waitKey(5) & 0xFF == 27:  # Exit on pressing 'Esc'
            break

cap.release()
cv2.destroyAllWindows()
